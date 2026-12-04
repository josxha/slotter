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

        Assert.Equal(new OidcProfile("s1", "anna", "anna@example.org", "Anna", "Muster"), p);
    }

    [Fact]
    public void Uses_custom_claim_names()
    {
        var p = OidcClaimMapper.Map(Principal(("sub", "s1"), ("uid", "anna"), ("mail", "a@example.org")),
            new OidcClaimMapping { UserName = "uid", Email = "mail" });

        Assert.Equal(("anna", "a@example.org"), (p!.UserName, p.Email));
    }

    [Fact]
    public void User_name_falls_back_to_email()
    {
        var p = OidcClaimMapper.Map(Principal(("sub", "s1"), ("email", "anna@example.org")), new OidcClaimMapping());

        Assert.Equal("anna@example.org", p!.UserName);
    }

    [Fact]
    public void Missing_and_empty_claims_are_null()
    {
        var p = OidcClaimMapper.Map(Principal(("sub", "s1"), ("preferred_username", " "), ("given_name", "")), new OidcClaimMapping());

        Assert.Equal(new OidcProfile("s1", null, null, null, null), p);
    }

    [Fact]
    public void Values_are_trimmed()
    {
        var p = OidcClaimMapper.Map(Principal(("sub", "s1"), ("preferred_username", " anna ")), new OidcClaimMapping());

        Assert.Equal("anna", p!.UserName);
    }

    [Fact]
    public void Without_subject_there_is_no_profile()
    {
        Assert.Null(OidcClaimMapper.Map(Principal(("preferred_username", "anna")), new OidcClaimMapping()));
    }
}
