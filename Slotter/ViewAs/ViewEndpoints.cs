using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Slotter.ViewAs;

/// <summary>
/// Form posts that start and end a view (view-as). Each re-issues the sign-in cookie and answers with a redirect, so the next page
/// loads with the new principal (an open circuit keeps its authentication state).
/// </summary>
public static class ViewEndpoints
{
    /// <summary>Kind of view posted to the start endpoint.</summary>
    public const string KindRoles = "roles";
    public const string KindUser = "user";

    /// <summary>
    /// Short-lived cookie set when a view ended because it was no longer allowed; read by the view banner on the next page. The same
    /// name marks the request that ended the view (<see cref="HttpContext.Items"/>).
    /// </summary>
    public const string EndedCookie = "Slotter.ViewEnded";

    public static IEndpointRouteBuilder MapViewAsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/account/view-as").RequireAuthorization();

        group.MapPost("/start", async (
            HttpContext context,
            ClaimsPrincipal user,
            [FromServices] ViewService views,
            [FromForm] string kind,
            [FromForm] string[]? roleIds,
            [FromForm] string? userId) =>
        {
            var persistent = (await context.AuthenticateAsync(IdentityConstants.ApplicationScheme)).Properties?.IsPersistent ?? false;
            var start = kind == KindUser
                ? await views.StartAsUserAsync(user, userId ?? "", persistent, context.RequestAborted)
                : await views.StartAsRolesAsync(user, roleIds ?? [], persistent, context.RequestAborted);
            if (start.Principal is null)
            {
                return Results.LocalRedirect($"~/view-as?error={start.Issue}");
            }

            // A view is not remembered: it ends when the browser closes.
            await context.SignInAsync(IdentityConstants.ApplicationScheme, start.Principal, new AuthenticationProperties { IsPersistent = false });
            return Results.LocalRedirect("~/");
        });

        group.MapPost("/end", async (
            HttpContext context,
            ClaimsPrincipal user,
            [FromServices] ViewService views,
            [FromForm] string? returnUrl) =>
        {
            var view = ViewClaims.Read(user);
            var viewer = await views.EndAsync(user, ViewEndReasons.Ended, context.RequestAborted);
            if (viewer is null)
            {
                await context.SignOutAsync(IdentityConstants.ApplicationScheme);
                return Results.LocalRedirect("~/");
            }

            await context.SignInAsync(IdentityConstants.ApplicationScheme, viewer,
                new AuthenticationProperties { IsPersistent = view?.ViewerPersistent ?? false });
            // The banner posts the base-relative path of the open page; anything else returns to the home page.
            var path = (returnUrl ?? "").TrimStart('/', '\\');
            return Results.LocalRedirect(path.Contains('\\') ? "~/" : $"~/{path}");
        });

        return endpoints;
    }

    /// <summary>
    /// Cookie check (<c>OnValidatePrincipal</c>) of every request in a view: a view that is no longer allowed ends, and the viewer
    /// continues with their own principal or is signed out. Outside a view, Identity's security stamp check runs as usual.
    /// A valid view skips that check: <see cref="ViewService.ValidateAsync"/> checks the viewer's stamp itself.
    /// </summary>
    public static async Task ValidatePrincipalAsync(CookieValidatePrincipalContext context)
    {
        if (ViewClaims.Read(context.Principal) is not { } view)
        {
            await SecurityStampValidator.ValidatePrincipalAsync(context);
            return;
        }

        var views = context.HttpContext.RequestServices.GetRequiredService<ViewService>();
        if (await views.ValidateAsync(context.Principal!, context.HttpContext.RequestAborted) is null)
        {
            return;
        }

        var viewer = await views.EndAsync(context.Principal!, ViewEndReasons.NoLongerAllowed, context.HttpContext.RequestAborted);
        if (viewer is null)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            return;
        }

        context.ReplacePrincipal(viewer);
        context.Properties.IsPersistent = view.ViewerPersistent;
        context.ShouldRenew = true;
        context.HttpContext.Items[EndedCookie] = true;
        context.HttpContext.Response.Cookies.Append(EndedCookie, "1", new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = context.HttpContext.Request.IsHttps,
            MaxAge = TimeSpan.FromMinutes(1),
            Path = context.HttpContext.Request.PathBase.HasValue ? context.HttpContext.Request.PathBase.Value : "/",
        });
    }
}
