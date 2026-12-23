using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Data;
using Slotter.Tests.Web;

namespace Slotter.Tests.Legal;

/// <summary>Document pages, links on the sign-in and registration pages, registration checkboxes and personal data (legal-documents, local-accounts).</summary>
public sealed class LegalPagesTests : IAsyncLifetime
{
    private const string Password = "Secret-123";
    private static readonly string Root = Directory.CreateTempSubdirectory("slotter-legal-pages-").FullName;
    private readonly SlotterWebFactory _factory = new(Settings());
    private HttpClient _client = default!;

    private static Dictionary<string, string> Settings()
    {
        File.WriteAllText(Path.Combine(Root, "terms.md"), "# Terms at Example Lab\n\n<script>alert(1)</script>\n\n[Contact](javascript:alert(1))");
        File.WriteAllText(Path.Combine(Root, "terms.de.md"), "# Nutzungsbedingungen");
        return new()
        {
            ["Legal:LegalNotice:Url"] = "https://example.org/imprint",
            ["Legal:PrivacyPolicy:Url"] = "https://example.org/privacy",
            ["Legal:TermsOfUse:File"] = Path.Combine(Root, "terms.md"),
            ["Legal:TermsOfUse:Files:de"] = Path.Combine(Root, "terms.de.md"),
        };
    }

    public Task InitializeAsync()
    {
        _client = _factory.Client();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Terms_page_shows_the_file_without_signing_in_and_escapes_html()
    {
        var response = await _client.GetAsync("/terms-of-use");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Terms at Example Lab", html);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
        Assert.DoesNotContain("javascript:alert", html);
        Assert.Contains("<title>Terms of use", html);
    }

    [Fact]
    public async Task Terms_page_shows_the_german_file()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/terms-of-use");
        request.Headers.Add("Cookie", ".AspNetCore.Culture=c%3Dde%7Cuic%3Dde");
        var html = await (await _client.SendAsync(request)).Content.ReadAsStringAsync();

        Assert.Contains("Nutzungsbedingungen", html);
        Assert.DoesNotContain("Terms at Example Lab", html);
    }

    [Fact]
    public async Task Document_given_as_url_has_no_page()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/privacy-policy")).StatusCode);
    }

    [Theory]
    [InlineData("/account/login")]
    [InlineData("/account/register")]
    public async Task Sign_in_and_registration_pages_link_the_documents(string path)
    {
        var html = await _client.GetStringAsync(path);

        Assert.Contains("href=\"https://example.org/imprint\"", html);
        Assert.Contains("href=\"https://example.org/privacy\"", html);
        Assert.Contains("href=\"terms-of-use\"", html);
        Assert.Contains("Legal notice", html);
    }

    [Fact]
    public async Task Registration_without_the_checkboxes_creates_no_account()
    {
        var response = await RegisterAsync(acceptTerms: false, confirmPrivacy: false);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(html, "Accept the terms of use to continue."));
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(html, "Confirm that you have read the privacy policy to continue."));
        Assert.Null(await FindAsync("anna@example.org"));
    }

    /// <summary>The browser posts the checkboxes under the names of the page's form model.</summary>
    [Fact]
    public async Task Checkboxes_post_the_fields_of_the_form_model()
    {
        var html = await _client.GetStringAsync("/account/register");

        Assert.Contains("data-mud-static-name=\"Input.AcceptTerms\"", html);
        Assert.Contains("data-mud-static-name=\"Input.ConfirmPrivacyPolicy\"", html);
    }

    [Fact]
    public async Task Registration_with_only_one_checkbox_creates_no_account()
    {
        var html = await (await RegisterAsync(acceptTerms: true, confirmPrivacy: false)).Content.ReadAsStringAsync();

        Assert.DoesNotContain("Accept the terms of use to continue.", html);
        Assert.Contains("Confirm that you have read the privacy policy to continue.", html);
        Assert.Null(await FindAsync("anna@example.org"));
    }

    [Fact]
    public async Task Registration_with_both_checkboxes_stores_the_times_and_the_download_contains_them()
    {
        var response = await RegisterAsync(acceptTerms: true, confirmPrivacy: true);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var user = await FindAsync("anna@example.org");
        Assert.NotNull(user?.TermsAcceptedAt);
        Assert.Equal(user.TermsAcceptedAt, user.PrivacyPolicyConfirmedAt);

        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var stored = (await users.FindByIdAsync(user.Id))!;
            stored.EmailConfirmed = true;
            await users.UpdateAsync(stored);
        }

        await _client.PostFormAsync("/account/login", "login", new() { ["Input.UserName"] = "anna@example.org", ["Input.Password"] = Password });
        var download = await _client.PostFormAsync("/account/manage/download-personal-data", null, [], formPage: "/account/manage/personal-data");
        var data = JsonSerializer.Deserialize<Dictionary<string, string>>(await download.Content.ReadAsStringAsync())!;
        Assert.Equal(user.TermsAcceptedAt.Value.ToString("O"), data["TermsAcceptedAt"]);
        Assert.Equal(user.PrivacyPolicyConfirmedAt!.Value.ToString("O"), data["PrivacyPolicyConfirmedAt"]);
    }

    private Task<HttpResponseMessage> RegisterAsync(bool acceptTerms, bool confirmPrivacy)
    {
        var fields = new Dictionary<string, string>
        {
            ["Input.Email"] = "anna@example.org",
            ["Input.Password"] = Password,
            ["Input.ConfirmPassword"] = Password,
        };
        if (acceptTerms)
        {
            fields["Input.AcceptTerms"] = "true";
        }

        if (confirmPrivacy)
        {
            fields["Input.ConfirmPrivacyPolicy"] = "true";
        }

        return _client.PostFormAsync("/account/register", "register", fields);
    }

    private async Task<ApplicationUser?> FindAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync(email);
    }
}

/// <summary>Without legal settings Slotter behaves as before.</summary>
public sealed class NoLegalDocumentsTests : IAsyncLifetime
{
    private readonly SlotterWebFactory _factory = new();
    private HttpClient _client = default!;

    public Task InitializeAsync()
    {
        _client = _factory.Client();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task No_links_no_checkboxes_and_no_pages()
    {
        var login = await _client.GetStringAsync("/account/login");
        var register = await _client.GetStringAsync("/account/register");

        Assert.DoesNotContain("legal-links", login);
        Assert.DoesNotContain("accept-terms", register);
        Assert.DoesNotContain("confirm-privacy-policy", register);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/terms-of-use")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/privacy-policy")).StatusCode);
    }

    [Fact]
    public async Task Confirmation_page_without_documents_goes_to_sign_in()
    {
        var response = await _client.GetAsync("/account/confirm-legal-documents");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/account/login", new Uri(new Uri("https://localhost"), response.Headers.Location!).AbsolutePath);
    }
}
