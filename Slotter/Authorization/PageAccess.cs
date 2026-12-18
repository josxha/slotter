using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Template;

namespace Slotter.Authorization;

/// <summary>
/// Answers whether a user may open a page of the app, by the <c>[Authorize]</c> attributes of the Razor component whose route matches
/// the path. Route constraints are not checked; the most specific template wins.
/// </summary>
public sealed class PageAccess(IAuthorizationService authorization, IAuthorizationPolicyProvider policies)
{
    private static readonly Lazy<List<PageRoute>> Routes = new(() => RoutesOf(typeof(PageAccess).Assembly));

    /// <summary>
    /// Whether <paramref name="user"/> may open <paramref name="target"/>, a base-relative URL such as <c>roles?q=1</c>. A path that
    /// matches no page (e.g. an endpoint) and a page without <c>[Authorize]</c> are allowed.
    /// </summary>
    public async Task<bool> MayOpenAsync(ClaimsPrincipal user, string target)
    {
        var page = Match(target);
        if (page is null || page.IsDefined(typeof(AllowAnonymousAttribute), inherit: true))
        {
            return true;
        }

        var policy = await AuthorizationPolicy.CombineAsync(policies, page.GetCustomAttributes<AuthorizeAttribute>(inherit: true));
        return policy is null || (await authorization.AuthorizeAsync(user, policy)).Succeeded;
    }

    private Type? Match(string target)
    {
        var end = target.IndexOfAny(['?', '#']);
        // Percent-encoded characters are decoded, as the router does before matching.
        var path = new PathString("/" + Uri.UnescapeDataString(end < 0 ? target : target[..end]).TrimStart('/'));
        foreach (var route in Routes.Value)
        {
            if (route.Matcher.TryMatch(path, new RouteValueDictionary()))
            {
                return route.Page;
            }
        }

        return null;
    }

    private sealed record PageRoute(TemplateMatcher Matcher, decimal Precedence, Type Page);

    private static List<PageRoute> RoutesOf(Assembly assembly) =>
        assembly.GetTypes()
            .Where(t => typeof(IComponent).IsAssignableFrom(t))
            .SelectMany(t => t.GetCustomAttributes<RouteAttribute>(inherit: false).Select(r =>
            {
                var template = TemplateParser.Parse(r.Template);
                return new PageRoute(new TemplateMatcher(template, new RouteValueDictionary()), RoutePrecedence.ComputeInbound(template), t);
            }))
            .OrderBy(r => r.Precedence)
            .ToList();
}
