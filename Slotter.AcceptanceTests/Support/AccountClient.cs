using System.Net;
using Slotter.Tests.Web;

namespace Slotter.AcceptanceTests.Support;

/// <summary>Outcome of a form post: whether the account is signed in afterwards, the redirect target and the page text.</summary>
public sealed record FormOutcome(HttpStatusCode Status, string? Location, string Html, bool SignedIn)
{
    /// <summary>Whether the page shows <paramref name="text"/> (HTML entities decoded).</summary>
    public bool Shows(string text) => WebUtility.HtmlDecode(Html).Contains(text, StringComparison.Ordinal);
}

/// <summary>
/// The app's account forms (sign-in, registration, password reset) posted over HTTP without a browser. Each instance is one browser
/// session with its own cookies.
/// </summary>
public sealed class AccountClient(SlotterDriver driver) : IDisposable
{
    private readonly CookieContainer _cookies = new();
    private HttpClient? _client;

    private HttpClient Client => _client ??= new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = _cookies })
    {
        BaseAddress = new Uri(driver.Server.BaseUrl),
    };

    public void Dispose() => _client?.Dispose();

    public bool HasSessionCookie =>
        _cookies.GetCookies(Client.BaseAddress!).Any(c => c.Name == ".AspNetCore.Identity.Application");

    /// <summary>
    /// Posts form <paramref name="formName"/> of <paramref name="path"/> with <paramref name="fields"/>, with the antiforgery token of
    /// <paramref name="formPage"/> (default: <paramref name="path"/>).
    /// </summary>
    public async Task<FormOutcome> PostAsync(string path, string formName, Dictionary<string, string> fields, string? formPage = null)
    {
        var response = await Client.PostFormAsync(path, formName, fields, formPage);
        return new FormOutcome(response.StatusCode, response.Headers.Location?.ToString(), await response.Content.ReadAsStringAsync(), HasSessionCookie);
    }

    /// <summary>Posts a form without a form name, e.g. a plain HTML form, with the antiforgery token of <paramref name="formPage"/>.</summary>
    public async Task<HttpResponseMessage> PostRawAsync(string action, string formPage) =>
        await Client.PostFormAsync(action, null, [], formPage);

    /// <summary>Headers sent with every request of this client, e.g. Accept-Language or Host.</summary>
    public System.Net.Http.Headers.HttpRequestHeaders Headers => Client.DefaultRequestHeaders;

    /// <summary>Signs out through the form in the account menu.</summary>
    public async Task SignOutAsync() =>
        await Client.PostFormAsync("/account/logout", null, new() { ["ReturnUrl"] = "" }, "/account/manage");

    public Task<FormOutcome> SignInAsync(string userName, string password, bool remember = false) =>
        PostAsync("/account/login", "login", new()
        {
            ["Input.UserName"] = userName,
            ["Input.Password"] = password,
            ["Input.RememberMe"] = remember ? "true" : "false",
        });

    public async Task<string> GetStringAsync(string path) => await Client.GetStringAsync(path);

    public async Task<HttpResponseMessage> GetAsync(string path) => await Client.GetAsync(path);

    /// <summary>Signs in through the OIDC provider from the login page and follows the redirects; the last response.</summary>
    public async Task<FormOutcome> SignInWithProviderAsync()
    {
        var response = await Slotter.Tests.Authentication.OidcSignInFactory.SignInWithProviderAsync(Client);
        return new FormOutcome(response.StatusCode, response.RequestMessage?.RequestUri?.AbsolutePath, await response.Content.ReadAsStringAsync(),
            HasSessionCookie);
    }

    /// <summary>Opens <paramref name="path"/> and follows the redirects; the last response and every path requested on the way.</summary>
    public async Task<(FormOutcome Outcome, List<string> Paths)> OpenAsync(string path)
    {
        var paths = new List<string> { path };
        var response = await Client.GetAsync(path);
        for (var i = 0; i < 10 && response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found or HttpStatusCode.SeeOther; i++)
        {
            paths.Add(response.Headers.Location!.ToString());
            response = await Client.GetAsync(response.Headers.Location);
        }

        return (new FormOutcome(response.StatusCode, response.RequestMessage?.RequestUri?.AbsolutePath, await response.Content.ReadAsStringAsync(),
            HasSessionCookie), paths);
    }

    /// <summary>Signs out through the form in the account menu; the response of the sign-out.</summary>
    public async Task<HttpResponseMessage> PostSignOutAsync(string returnUrl) =>
        await Client.PostFormAsync("/account/logout", null, new() { ["ReturnUrl"] = returnUrl }, "/account/manage");
}
