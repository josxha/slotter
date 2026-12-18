using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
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
using Slotter.Tests.Web;

namespace Slotter.Tests.Authentication;

/// <summary>
/// The application with its own test database, a recording email service and a test scheme <c>oidc</c> that stands in
/// for the provider: a challenge signs in to the external cookie with <see cref="TestProvider.Claims"/> and redirects
/// back like the real callback, or reports a provider error.
/// </summary>
/// <param name="withProvider">False: no external scheme, as with <c>Oidc:Enabled</c> = false.</param>
public sealed class OidcSignInFactory(bool withProvider = true) : SlotterWebFactory(new Dictionary<string, string>
{
    ["App:PublicUrl"] = "https://slotter.example.org/",
    ["Email:Enabled"] = "true",
    ["Email:Host"] = "smtp.example.org",
    ["Email:FromAddress"] = "slotter@example.org",
})
{
    public TestProvider Provider { get; } = new();
    public List<EmailMessage> Emails { get; } = [];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailService>();
            services.AddSingleton<IEmailService>(new RecordingEmailService(Emails));
            if (withProvider)
            {
                AddTestProvider(services, Provider);
            }
        });
    }

    /// <summary>Registers <paramref name="provider"/> as the scheme <c>oidc</c> in place of a real provider.</summary>
    public static void AddTestProvider(IServiceCollection services, TestProvider provider)
    {
        services.AddSingleton(provider);
        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, TestProviderHandler>(OidcOptions.Scheme, "Test provider", _ => { });
    }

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
        var token = await client.AntiforgeryTokenAsync("/account/login");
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

    public static Task<HttpResponseMessage> PostFormAsync(HttpClient client, string path, string formName, Dictionary<string, string> fields) =>
        client.PostFormAsync(path, formName, fields);

    public static async Task<HttpResponseMessage> FollowAsync(HttpClient client, HttpResponseMessage response)
    {
        for (var i = 0; i < 10 && response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found or HttpStatusCode.SeeOther; i++)
        {
            response = await client.GetAsync(response.Headers.Location);
        }

        return response;
    }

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
