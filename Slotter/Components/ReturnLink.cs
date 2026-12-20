using Microsoft.AspNetCore.WebUtilities;

namespace Slotter.Components;

/// <summary>
/// Page to go back to, passed in the query (<c>returnUrl</c>), e.g. from the calendar to a booking and back to the same calendar view.
/// </summary>
public static class ReturnLink
{
    public const string Parameter = "returnUrl";

    /// <summary><paramref name="href"/> with <paramref name="returnUrl"/> as page to go back to, if it is a page of this app.</summary>
    public static string With(string href, string? returnUrl) =>
        IsLocal(returnUrl) ? QueryHelpers.AddQueryString(href, Parameter, returnUrl!) : href;

    /// <summary><paramref name="returnUrl"/> if it is a page of this app, else <paramref name="fallback"/>.</summary>
    public static string Or(string? returnUrl, string fallback) => IsLocal(returnUrl) ? returnUrl! : fallback;

    /// <summary>
    /// Only paths relative to the app base (e.g. <c>calendar?date=2030-01-14</c>), so that a crafted link cannot lead to another site.
    /// </summary>
    public static bool IsLocal(string? url) =>
        !string.IsNullOrEmpty(url)
        && url[0] is not ('/' or '\\')
        && !url.Any(c => char.IsWhiteSpace(c) || char.IsControl(c))
        && Uri.TryCreate(url, UriKind.Relative, out _);
}
