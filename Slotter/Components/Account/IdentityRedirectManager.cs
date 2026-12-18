using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.Resources;

namespace Slotter.Components.Account;

internal sealed class IdentityRedirectManager(
    NavigationManager navigationManager,
    IStringLocalizer<AppStrings> localizer,
    IUserClaimsPrincipalFactory<ApplicationUser> principals,
    PageAccess pageAccess)
{
    public const string StatusCookieName = "Identity.StatusMessage";

    private static readonly CookieBuilder StatusCookieBuilder = new()
    {
        SameSite = SameSiteMode.Strict,
        HttpOnly = true,
        IsEssential = true,
        MaxAge = TimeSpan.FromSeconds(5),
    };

    public void RedirectTo(string? uri)
    {
        navigationManager.NavigateTo(LocalTarget(uri, navigationManager.BaseUri));
    }

    /// <summary>
    /// Redirects <paramref name="user"/> after sign-in to <paramref name="returnUrl"/>, or to the home page if it leads outside the app
    /// or to a page the user may not open. The request still carries the principal from before sign-in, so the user's is created here.
    /// </summary>
    public async Task RedirectAfterSignInAsync(string? returnUrl, ApplicationUser user)
    {
        var target = LocalTarget(returnUrl, navigationManager.BaseUri);
        var allowed = target == "" || await pageAccess.MayOpenAsync(await principals.CreateAsync(user), target);
        navigationManager.NavigateTo(allowed ? target : "");
    }

    /// <summary>
    /// Returns <paramref name="uri"/> as a normalized base-relative target, or "" (the home page) if it leads outside the app.
    /// Relative URIs are resolved against <paramref name="baseUri"/>; a path outside the path base leads outside the app.
    /// Prevents open redirects. Absolute URLs on the app's host and path base are accepted regardless of scheme,
    /// because behind a TLS-terminating proxy the browser URL (https) and the server's base URI (http) can differ.
    /// </summary>
    internal static string LocalTarget(string? uri, string baseUri)
    {
        if (string.IsNullOrEmpty(uri))
        {
            return "";
        }

        var baseAbsolute = new Uri(baseUri, UriKind.Absolute);
        if (Uri.IsWellFormedUriString(uri, UriKind.Relative))
        {
            if (!StaysInApp(uri))
            {
                return "";
            }

            // Resolved like the browser does, so dot segments ("./roles", "/x/../roles") are removed before the page check.
            uri = new Uri(baseAbsolute, uri).AbsoluteUri;
        }

        if (!Uri.TryCreate(uri, UriKind.Absolute, out var target)
            || target.Scheme is not ("http" or "https")
            || !string.Equals(target.Host, baseAbsolute.Host, StringComparison.OrdinalIgnoreCase)
            || !(target.Port == baseAbsolute.Port || target.IsDefaultPort && baseAbsolute.IsDefaultPort))
        {
            return "";
        }

        var basePath = baseAbsolute.AbsolutePath;
        var pathAndQuery = target.PathAndQuery + target.Fragment;
        if (!pathAndQuery.StartsWith(basePath, StringComparison.Ordinal)
            && !(pathAndQuery + "/").Equals(basePath, StringComparison.Ordinal))
        {
            return "";
        }

        var relative = pathAndQuery.Length > basePath.Length ? pathAndQuery[basePath.Length..] : "";
        return StaysInApp(relative) ? relative : "";
    }

    /// <summary>A protocol-relative target ("//host") would be resolved to another host.</summary>
    private static bool StaysInApp(string relative) => !relative.StartsWith("//", StringComparison.Ordinal);

    public void RedirectTo(string uri, Dictionary<string, object?> queryParameters)
    {
        var uriWithoutQuery = navigationManager.ToAbsoluteUri(uri).GetLeftPart(UriPartial.Path);
        var newUri = navigationManager.GetUriWithQueryParameters(uriWithoutQuery, queryParameters);
        RedirectTo(newUri);
    }

    public void RedirectToWithStatus(string uri, string message, HttpContext context)
    {
        context.Response.Cookies.Append(StatusCookieName, message, StatusCookieBuilder.Build(context));
        RedirectTo(uri);
    }

    private string CurrentPath => navigationManager.ToAbsoluteUri(navigationManager.Uri).GetLeftPart(UriPartial.Path);

    public void RedirectToCurrentPage() => RedirectTo(CurrentPath);

    public void RedirectToCurrentPageWithStatus(string message, HttpContext context)
        => RedirectToWithStatus(CurrentPath, message, context);

    public void RedirectToInvalidUser(UserManager<ApplicationUser> userManager, HttpContext context)
        => RedirectToWithStatus("account/invalid-user",
            localizer["Error_UnableToLoadUser", userManager.GetUserId(context.User) ?? ""], context);
}