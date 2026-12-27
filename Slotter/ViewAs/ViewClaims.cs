using System.Security.Claims;

namespace Slotter.ViewAs;

/// <summary>
/// A view as roles or as a user, as carried by the sign-in cookie (view-as). In a view as user the principal is the viewed user's,
/// in a view as roles the viewer's own; both carry the viewer, like the actor claim <c>act</c> of RFC 8693.
/// </summary>
/// <param name="ViewerId">Id of the user who started the view.</param>
/// <param name="ViewerStamp">Security stamp of the viewer when the view started; a changed stamp ends the view.</param>
/// <param name="ViewerPersistent">Whether the viewer's own cookie was persistent ("remember me"), restored when the view ends.</param>
/// <param name="ViewedUserId">Id of the viewed user in a view as user; null in a view as roles.</param>
/// <param name="RoleIds">Selected roles in a view as roles; empty in a view as user.</param>
/// <param name="RoleNames">Names of <paramref name="RoleIds"/> when the view started, for display.</param>
public sealed record ActiveView(
    string ViewerId,
    string? ViewerStamp,
    bool ViewerPersistent,
    string? ViewedUserId,
    IReadOnlyList<string> RoleIds,
    IReadOnlyList<string> RoleNames)
{
    public bool IsUserView => ViewedUserId is not null;
}

/// <summary>Claims of a view (see <see cref="ActiveView"/>).</summary>
public static class ViewClaims
{
    public const string Viewer = "slotter:viewer";
    public const string ViewerStamp = "slotter:viewer_stamp";
    public const string ViewerPersistent = "slotter:viewer_persistent";

    /// <summary>One claim per selected role id in a view as roles.</summary>
    public const string Role = "slotter:view_role";

    /// <summary>One claim per selected role name, in the order of <see cref="Role"/>.</summary>
    public const string RoleName = "slotter:view_role_name";

    private static readonly string[] All = [Viewer, ViewerStamp, ViewerPersistent, Role, RoleName];

    /// <summary>The view carried by <paramref name="principal"/>, or null outside a view.</summary>
    public static ActiveView? Read(ClaimsPrincipal? principal)
    {
        if (principal?.FindFirstValue(Viewer) is not { Length: > 0 } viewer)
        {
            return null;
        }

        var roleIds = principal.FindAll(Role).Select(c => c.Value).ToList();
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return new ActiveView(
            viewer,
            principal.FindFirstValue(ViewerStamp),
            principal.FindFirstValue(ViewerPersistent) == "true",
            roleIds.Count == 0 && userId != viewer ? userId : null,
            roleIds,
            principal.FindAll(RoleName).Select(c => c.Value).ToList());
    }

    /// <summary>Adds the claims of a view to <paramref name="identity"/>.</summary>
    public static void Add(ClaimsIdentity identity, string viewerId, string? viewerStamp, bool viewerPersistent,
        IReadOnlyList<(string Id, string Name)> roles)
    {
        identity.AddClaim(new Claim(Viewer, viewerId));
        if (viewerStamp is not null)
        {
            identity.AddClaim(new Claim(ViewerStamp, viewerStamp));
        }

        identity.AddClaim(new Claim(ViewerPersistent, viewerPersistent ? "true" : "false"));
        foreach (var (id, name) in roles)
        {
            identity.AddClaim(new Claim(Role, id));
            identity.AddClaim(new Claim(RoleName, name));
        }
    }

    /// <summary>Copies the claims of a view from <paramref name="from"/> to <paramref name="to"/>, e.g. when the principal is refreshed.</summary>
    public static void Copy(ClaimsPrincipal from, ClaimsPrincipal to)
    {
        if (to.Identity is not ClaimsIdentity identity)
        {
            return;
        }

        foreach (var claim in from.Claims.Where(c => All.Contains(c.Type)))
        {
            identity.AddClaim(new Claim(claim.Type, claim.Value));
        }
    }
}
