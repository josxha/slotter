using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace Slotter.Authentication;

/// <summary>
/// A directory sign-in that waits for the legal confirmation before its account is created. The verified directory entry and
/// "remember me" are kept in an encrypted cookie for <see cref="Lifetime"/>; the password is not kept. See decision 051.
/// </summary>
public sealed class PendingLdapSignIn(IDataProtectionProvider protection, TimeProvider clock)
{
    public const string CookieName = ".Slotter.PendingSignIn";

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private readonly IDataProtector _protector = protection.CreateProtector("Slotter.PendingLdapSignIn");

    public sealed record Entry(LdapUserInfo User, bool RememberMe);

    private sealed record Payload(Entry Entry, DateTimeOffset Expires);

    /// <summary>Browsers drop cookies over about 4 KB silently; a larger entry is not stored.</summary>
    public const int MaxCookieLength = 3800;

    /// <summary>Stores the entry; false if the protected entry is longer than <see cref="MaxCookieLength"/>.</summary>
    public bool Store(HttpContext context, LdapUserInfo user, bool rememberMe)
    {
        // The expiry is inside the protected payload, measured with the app's clock.
        var expires = clock.GetUtcNow() + Lifetime;
        var value = _protector.Protect(JsonSerializer.Serialize(new Payload(new Entry(user, rememberMe), expires)));
        if (value.Length > MaxCookieLength)
        {
            return false;
        }

        context.Response.Cookies.Append(CookieName, value, new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps,
            Path = context.Request.PathBase.Add("/account").Value,
        });
        return true;
    }

    /// <summary>The pending entry, or null if there is none, it expired or it was tampered with.</summary>
    public Entry? Read(HttpContext context)
    {
        if (!context.Request.Cookies.TryGetValue(CookieName, out var value) || string.IsNullOrEmpty(value))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<Payload>(_protector.Unprotect(value)) is { } payload && payload.Expires > clock.GetUtcNow() ? payload.Entry : null;
        }
        catch (Exception e) when (e is System.Security.Cryptography.CryptographicException or JsonException)
        {
            return null;
        }
    }

    public void Clear(HttpContext context) =>
        context.Response.Cookies.Delete(CookieName, new CookieOptions { Path = context.Request.PathBase.Add("/account").Value });
}
