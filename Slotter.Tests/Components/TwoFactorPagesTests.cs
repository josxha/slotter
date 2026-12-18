using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Data;
using Slotter.Tests.Web;

namespace Slotter.Tests.Components;

/// <summary>
/// Two-factor authentication pages through HTTP with the real form mapping: set up an authenticator app, recovery codes,
/// sign-in with a recovery code, disable and reset.
/// </summary>
public sealed partial class TwoFactorPagesTests : IAsyncLifetime
{
    private const string Password = "Secret-123";
    private readonly SlotterWebFactory _factory = new();
    private HttpClient _client = default!;

    public async Task InitializeAsync()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(new ApplicationUser { UserName = "ben", Email = "ben@example.org", EmailConfirmed = true }, Password)).Succeeded);
        }

        _client = await SignInAsync();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private async Task<HttpClient> SignInAsync()
    {
        var client = _factory.Client();
        await client.PostFormAsync("/account/login", "login", new() { ["Input.UserName"] = "ben", ["Input.Password"] = Password });
        return client;
    }

    private async Task<T> WithUserAsync<T>(Func<UserManager<ApplicationUser>, ApplicationUser, Task<T>> action)
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return await action(users, (await users.FindByNameAsync("ben"))!);
    }

    private Task<bool> TwoFactorEnabledAsync() => WithUserAsync((users, user) => users.GetTwoFactorEnabledAsync(user));

    /// <summary>Turns two-factor authentication on through the page and returns the authenticator key and recovery codes page.</summary>
    private async Task<(string Key, string Page)> EnableAsync()
    {
        await _client.GetStringAsync("/account/manage/enable-authenticator");
        var key = (await WithUserAsync((users, user) => users.GetAuthenticatorKeyAsync(user)))!;

        var response = await _client.PostFormAsync("/account/manage/enable-authenticator", "send-code", new() { ["Input.Code"] = Code(key) });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (key, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Valid_code_turns_two_factor_on_and_shows_recovery_codes()
    {
        var (_, page) = await EnableAsync();

        Assert.True(await TwoFactorEnabledAsync());
        Assert.Equal(10, RecoveryCodePattern().Matches(page).Count);
    }

    [Fact]
    public async Task Invalid_code_keeps_two_factor_off()
    {
        await _client.GetStringAsync("/account/manage/enable-authenticator");

        var response = await _client.PostFormAsync("/account/manage/enable-authenticator", "send-code", new() { ["Input.Code"] = "000 000" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(await TwoFactorEnabledAsync());
    }

    [Fact]
    public async Task Two_factor_page_links_to_disable_and_new_recovery_codes()
    {
        await EnableAsync();

        var page = await _client.GetStringAsync("/account/manage/two-factor-authentication");
        Assert.Contains("account/manage/disable-2fa", page);
        Assert.Contains("account/manage/generate-recovery-codes", page);
    }

    [Fact]
    public async Task New_recovery_codes_replace_the_old_ones()
    {
        var (_, first) = await EnableAsync();
        var old = RecoveryCodePattern().Matches(first).Select(m => m.Value).ToHashSet();

        var response = await _client.PostFormAsync("/account/manage/generate-recovery-codes", "generate-recovery-codes", []);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var codes = RecoveryCodePattern().Matches(await response.Content.ReadAsStringAsync()).Select(m => m.Value).ToList();
        Assert.Equal(10, codes.Count);
        Assert.Empty(codes.Intersect(old));
    }

    [Fact]
    public async Task Recovery_code_signs_in_once()
    {
        var (_, page) = await EnableAsync();
        var code = RecoveryCodePattern().Match(page).Value;

        using var first = _factory.Client();
        var password = await first.PostFormAsync("/account/login", "login", new() { ["Input.UserName"] = "ben", ["Input.Password"] = Password });
        Assert.Contains("login-with-2fa", password.Headers.Location!.ToString());
        var signedIn = await first.PostFormAsync("/account/login-with-recovery-code", "login-with-recovery-code", new() { ["Input.RecoveryCode"] = code });
        Assert.Equal(HttpStatusCode.Redirect, signedIn.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync("/account/manage")).StatusCode);

        using var second = _factory.Client();
        await second.PostFormAsync("/account/login", "login", new() { ["Input.UserName"] = "ben", ["Input.Password"] = Password });
        var reused = await second.PostFormAsync("/account/login-with-recovery-code", "login-with-recovery-code", new() { ["Input.RecoveryCode"] = code });
        Assert.Equal(HttpStatusCode.OK, reused.StatusCode);
        Assert.Equal(9, await WithUserAsync((users, user) => users.CountRecoveryCodesAsync(user)));
    }

    [Fact]
    public async Task Sign_in_with_authenticator_code_remembers_the_browser_until_forgotten()
    {
        var (key, _) = await EnableAsync();

        using var browser = _factory.Client();
        await browser.PostFormAsync("/account/login", "login", new() { ["Input.UserName"] = "ben", ["Input.Password"] = Password });
        var response = await browser.PostFormAsync("/account/login-with-2fa", "login-with-2fa",
            new() { ["Input.TwoFactorCode"] = Code(key), ["Input.RememberMachine"] = "true" });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/account/manage")).StatusCode);

        var forget = await browser.PostFormAsync("/account/manage/two-factor-authentication", "forget-browser", []);
        Assert.Equal(HttpStatusCode.Redirect, forget.StatusCode);
        Assert.Contains("account/manage/two-factor-authentication", forget.Headers.Location!.ToString());
        Assert.DoesNotContain("forget-browser", await browser.GetStringAsync("/account/manage/two-factor-authentication"));
    }

    [Fact]
    public async Task Disable_turns_two_factor_off()
    {
        await EnableAsync();
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/account/manage/disable-2fa")).StatusCode);

        var response = await _client.PostFormAsync("/account/manage/disable-2fa", "disable-2fa", []);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.False(await TwoFactorEnabledAsync());
    }

    [Fact]
    public async Task Disable_without_two_factor_is_rejected()
    {
        var response = await _client.GetAsync("/account/manage/disable-2fa");

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Reset_changes_the_key_and_turns_two_factor_off()
    {
        var (key, _) = await EnableAsync();
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/account/manage/reset-authenticator")).StatusCode);

        var response = await _client.PostFormAsync("/account/manage/reset-authenticator", "reset-authenticator", []);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.False(await TwoFactorEnabledAsync());
        Assert.NotEqual(key, await WithUserAsync((users, user) => users.GetAuthenticatorKeyAsync(user)));
    }

    [Fact]
    public async Task Set_password_page_sends_accounts_with_a_password_to_change_password()
    {
        var response = await _client.GetAsync("/account/manage/set-password");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("account/manage/change-password", response.Headers.Location!.ToString());
    }

    /// <summary>The current authenticator code (RFC 6238: HMAC-SHA1, 30 s, 6 digits). Identity checks it against the real time.</summary>
    private static string Code(string key)
    {
        var counter = BitConverter.GetBytes(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30);
        if (BitConverter.IsLittleEndian)
        {
            Array.Reverse(counter);
        }

        var hash = HMACSHA1.HashData(Base32(key), counter);
        var start = hash[^1] & 0x0f;
        var value = ((hash[start] & 0x7f) << 24) | (hash[start + 1] << 16) | (hash[start + 2] << 8) | hash[start + 3];
        return (value % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    private static byte[] Base32(string text)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = string.Concat(text.Trim('=').ToUpperInvariant().Select(c => Convert.ToString(alphabet.IndexOf(c), 2).PadLeft(5, '0')));
        return [.. Enumerable.Range(0, bits.Length / 8).Select(i => Convert.ToByte(bits.Substring(i * 8, 8), 2))];
    }

    [GeneratedRegex(@"(?<=<code class=""recovery-code""[^>]*>)[^<]+(?=</code>)")]
    private static partial Regex RecoveryCodePattern();
}
