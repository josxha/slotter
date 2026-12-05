using System.Security.Claims;
using Slotter.Authentication;

namespace Slotter.Tests.Authentication;

public class OidcClaimMapperTests
{
    private static ClaimsPrincipal Principal(params (string Type, string Value)[] claims) =>
        new(new ClaimsIdentity(claims.Select(c => new Claim(c.Type, c.Value)), "oidc"));

    [Fact]
    public void Maps_configured_claims()
    {
        var p = OidcClaimMapper.Map(
            Principal(("sub", "s1"), ("preferred_username", "anna"), ("email", "anna@example.org"), ("given_name", "Anna"), ("family_name", "Muster")),
            new OidcClaimMapping());

        Assert.Equal(("anna", "anna@example.org", "Anna", "Muster"), (p.UserName, p.Email, p.FirstName, p.LastName));
    }

    [Fact]
    public void Uses_custom_claim_names()
    {
        var p = OidcClaimMapper.Map(Principal(("sub", "s1"), ("uid", "anna"), ("mail", "a@example.org")),
            new OidcClaimMapping { UserName = "uid", Email = "mail" });

        Assert.Equal(("anna", "a@example.org"), (p.UserName, p.Email));
    }

    [Fact]
    public void User_name_falls_back_to_email()
    {
        var p = OidcClaimMapper.Map(Principal(("sub", "s1"), ("email", "anna@example.org")), new OidcClaimMapping());

        Assert.Equal("anna@example.org", p.UserName);
    }

    [Fact]
    public void Missing_and_empty_claims_are_null()
    {
        var p = OidcClaimMapper.Map(Principal(("sub", "s1"), ("preferred_username", " "), ("given_name", "")), new OidcClaimMapping());

        Assert.Equal((null, null, null, null), (p.UserName, p.Email, p.FirstName, p.LastName));
    }

    [Fact]
    public void Values_are_trimmed()
    {
        var p = OidcClaimMapper.Map(Principal(("sub", "s1"), ("preferred_username", " anna ")), new OidcClaimMapping());

        Assert.Equal("anna", p.UserName);
    }

    [Fact]
    public void Unverified_email_is_ignored_and_not_used_as_user_name()
    {
        var p = OidcClaimMapper.Map(Principal(("sub", "s1"), ("email", "anna@example.org"), ("email_verified", "false")), new OidcClaimMapping());

        Assert.Equal((null, null), (p.UserName, p.Email));
    }

    [Theory]
    [InlineData("true")]
    [InlineData(null)]
    public void Verified_or_unspecified_email_is_used(string? verified)
    {
        var claims = verified is null
            ? Principal(("sub", "s1"), ("email", "anna@example.org"))
            : Principal(("sub", "s1"), ("email", "anna@example.org"), ("email_verified", verified));

        Assert.Equal("anna@example.org", OidcClaimMapper.Map(claims, new OidcClaimMapping()).Email);
    }

    [Fact]
    public void Maps_custom_attributes_and_reports_missing_claims_as_null()
    {
        var mapping = new OidcClaimMapping { Attributes = { ["student-number"] = "student_id", ["department"] = "dept" } };

        var p = OidcClaimMapper.Map(Principal(("sub", "s1"), ("student_id", "123456")), mapping);

        Assert.Equal("123456", p.Attributes["student-number"]);
        Assert.Null(p.Attributes["department"]);
    }
}
