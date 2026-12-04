using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Slotter.Authentication;
using Slotter.Data;
using Slotter.Email;
using Slotter.EventLog;

namespace Slotter.Tests.Authentication;

/// <summary>
/// The application with a SQLite file database, a recording email service and a test scheme <c>oidc</c> that stands in
/// for the provider: a challenge signs in to the external cookie with <see cref="TestProvider.Claims"/> and redirects
/// back like the real callback, or reports a provider error.
/// </summary>
/// <param name="withProvider">False: no external scheme, as with <c>Oidc:Enabled</c> = false.</param>
public sealed partial class OidcSignInFactory(bool withProvider = true) : WebApplicationFactory<Program>
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"slotter-it-{Guid.NewGuid():N}");

    public TestProvider Provider { get; } = new();
    public List<EmailMessage> Emails { get; } = [];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(_dir);
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"DataSource={Path.Combine(_dir, "app.db")};Pooling=false");
        builder.UseSetting("Serilog:WriteTo:1:Args:path", Path.Combine(_dir, "logs", "slotter-.json"));
        builder.UseSetting("App:PublicUrl", "https://slotter.example.org/");
        builder.UseSetting("Email:Enabled", "true");
        builder.UseSetting("Email:Host", "smtp.example.org");
        builder.UseSetting("Email:FromAddress", "slotter@example.org");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(Provider);
            services.RemoveAll<IEmailService>();
            services.AddSingleton<IEmailService>(new RecordingEmailService(Emails));
            if (withProvider)
            {
                services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, TestProviderHandler>(OidcOptions.Scheme, "Test provider", _ => { });
            }
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
            // Log file may still be open; the temp directory is cleaned up by the OS.
        }
    }

    public HttpClient Client() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });

    public async Task<T> WithUsersAsync<T>(Func<UserManager<ApplicationUser>, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>());
    }

    public async Task<List<EventLogEntry>> EventsAsync()
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().EventLogEntries.AsNoTracking().OrderBy(e => e.Id).ToListAsync();
    }

    /// <summary>Starts the OIDC sign-in from the login page and follows redirects; returns the last response.</summary>
    public static async Task<HttpResponseMessage> SignInWithProviderAsync(HttpClient client, string returnUrl = "/")
    {
        var token = await TokenAsync(client, "/account/login");
        var response = await client.PostAsync("/account/perform-external-login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["provider"] = OidcOptions.Scheme,
            ["returnUrl"] = returnUrl,
            ["__RequestVerificationToken"] = token,
        }));
        return await FollowAsync(client, response);
    }

    /// <summary>Signs in a local account with the login form.</summary>
    public static async Task SignInLocalAsync(HttpClient client, string userName, string password)
    {
        var response = await PostFormAsync(client, "/account/login", "login", new() { ["Input.UserName"] = userName, ["Input.Password"] = password });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    public static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string path, string formName, Dictionary<string, string> fields)
    {
        var token = await TokenAsync(client, path);
        fields["_handler"] = formName;
        fields["__RequestVerificationToken"] = token;
        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
    }

    public static async Task<HttpResponseMessage> FollowAsync(HttpClient client, HttpResponseMessage response)
    {
        for (var i = 0; i < 10 && response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found or HttpStatusCode.SeeOther; i++)
        {
            response = await client.GetAsync(response.Headers.Location);
        }

        return response;
    }

    private static async Task<string> TokenAsync(HttpClient client, string path)
    {
        var html = await client.GetStringAsync(path);
        return TokenPattern().Match(html) is { Success: true } m ? WebUtility.HtmlDecode(m.Groups[1].Value)
            : throw new InvalidOperationException($"No antiforgery token on {path}.");
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex TokenPattern();

    public sealed class TestProvider
    {
        public List<Claim> Claims { get; set; } = [];

        /// <summary>When set, the provider reports this error instead of signing in.</summary>
        public string? Error { get; set; }
    }

    private sealed class TestProviderHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, TestProvider provider)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(AuthenticateResult.NoResult());

        protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            if (provider.Error is not null)
            {
                var failure = new RemoteFailureContext(Context, Scheme, new OpenIdConnectOptions(), new AuthenticationFailureException(provider.Error))
                {
                    Properties = properties,
                };
                await OidcExtensions.OnRemoteFailureAsync(failure);
                return;
            }

            var principal = new ClaimsPrincipal(new ClaimsIdentity(provider.Claims, OidcOptions.Scheme));
            await Context.SignInAsync(IdentityConstants.ExternalScheme, principal, properties);
            Response.Redirect(properties.RedirectUri!);
        }
    }

    private sealed class RecordingEmailService(List<EmailMessage> sent) : IEmailService
    {
        public Task<bool> SendAsync(EmailMessage message, CancellationToken ct = default)
        {
            lock (sent)
            {
                sent.Add(message);
            }

            return Task.FromResult(true);
        }
    }
}
