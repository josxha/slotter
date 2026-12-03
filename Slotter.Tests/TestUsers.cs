using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Slotter.Data;

namespace Slotter.Tests;

internal static class TestUsers
{
    /// <summary>Adds a user (id = user name) with the given role ids.</summary>
    public static ApplicationUser AddUser(ApplicationDbContext db, string id, string? firstName = null, string? lastName = null,
        string? email = null, params string[] roleIds)
    {
        var user = new ApplicationUser
        {
            Id = id,
            UserName = id,
            NormalizedUserName = id.ToUpperInvariant(),
            Email = email,
            FirstName = firstName,
            LastName = lastName
        };
        db.Users.Add(user);
        foreach (var roleId in roleIds)
        {
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = id, RoleId = roleId });
        }

        db.SaveChanges();
        return user;
    }

    /// <summary>Signed-in principal as produced by Identity: user id, user name, optional email. Null: anonymous.</summary>
    public static ClaimsPrincipal Principal(string? userId, string? name = null, string? email = null)
    {
        if (userId is null)
        {
            return new ClaimsPrincipal(new ClaimsIdentity());
        }

        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, userId), new(ClaimTypes.Name, name ?? userId) };
        if (email is not null)
        {
            claims.Add(new Claim(ClaimTypes.Email, email));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }
}
