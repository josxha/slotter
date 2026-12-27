using System.Globalization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Slotter.Authentication;
using Slotter.Components.Account;
using Slotter.Components.Account.Pages.Manage;
using Slotter.Data;

namespace Microsoft.AspNetCore.Routing;

internal static class IdentityComponentsEndpointRouteBuilderExtensions
{
    // These endpoints are required by the Identity Razor components defined in the /Components/Account/Pages directory of this project.
    public static IEndpointConventionBuilder MapAdditionalIdentityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var accountGroup = endpoints.MapGroup("/account");

        accountGroup.MapPost("/perform-external-login", (
            HttpContext context,
            [FromServices] SignInManager<ApplicationUser> signInManager,
            [FromForm] string provider,
            [FromForm] string returnUrl) =>
        {
            var properties = ExternalSignIn.Properties(context, signInManager, provider, returnUrl);
            return TypedResults.Challenge(properties, [provider]);
        });

        accountGroup.MapPost("/logout", async (
            ClaimsPrincipal user,
            [FromServices] SignInManager<ApplicationUser> signInManager,
            [FromServices] SignInModes modes,
            [FromServices] Slotter.ViewAs.ViewService views,
            [FromForm] string returnUrl) =>
        {
            if (Slotter.ViewAs.ViewClaims.Read(user) is not null)
            {
                await views.EndAsync(user, Slotter.ViewAs.ViewEndReasons.SignedOut);
            }

            await signInManager.SignOutAsync();
            // Returning to a page that needs an account would sign the user in again at the provider right away.
            return TypedResults.LocalRedirect(modes.OidcOnly ? "~/account/signed-out" : $"~/{returnUrl}");
        });

        var manageGroup = accountGroup.MapGroup("/manage").RequireAuthorization();

        var loggerFactory = endpoints.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var downloadLogger = loggerFactory.CreateLogger("DownloadPersonalData");

        manageGroup.MapPost("/download-personal-data", async (
            HttpContext context,
            [FromServices] UserManager<ApplicationUser> userManager,
            [FromServices] ApplicationDbContext db,
            [FromServices] AuthenticationStateProvider authenticationStateProvider) =>
        {
            var user = await userManager.GetUserAsync(context.User);
            if (user is null)
            {
                return Results.NotFound($"Unable to load user with ID '{userManager.GetUserId(context.User)}'.");
            }

            var userId = await userManager.GetUserIdAsync(user);
            downloadLogger.LogInformation("User with ID '{UserId}' asked for their personal data.", userId);

            // Only include personal data for download
            var personalData = new Dictionary<string, string>();
            var personalDataProps = typeof(ApplicationUser).GetProperties()
                .Where(prop => Attribute.IsDefined(prop, typeof(PersonalDataAttribute)));
            foreach (var p in personalDataProps)
            {
                personalData.Add(p.Name, p.GetValue(user) switch
                {
                    null => "null",
                    DateTime time => time.ToString("O", CultureInfo.InvariantCulture), // UTC, culture-independent
                    var value => value.ToString() ?? "null",
                });
            }

            var logins = await userManager.GetLoginsAsync(user);
            foreach (var l in logins)
            {
                personalData.Add($"{l.LoginProvider} external login provider key", l.ProviderKey);
            }

            // All stored custom attribute values, including those of attributes no longer defined.
            foreach (var a in await db.UserAttributeValues.AsNoTracking().Where(v => v.UserId == userId).OrderBy(v => v.Key).ToListAsync())
            {
                personalData.Add($"attr:{a.Key}", a.Value);
            }

            personalData.Add("Authenticator Key", (await userManager.GetAuthenticatorKeyAsync(user))!);
            var fileBytes = JsonSerializer.SerializeToUtf8Bytes(personalData);

            context.Response.Headers.TryAdd("Content-Disposition", "attachment; filename=PersonalData.json");
            return TypedResults.File(fileBytes, contentType: "application/json", fileDownloadName: "PersonalData.json");
        });

        return accountGroup;
    }
}