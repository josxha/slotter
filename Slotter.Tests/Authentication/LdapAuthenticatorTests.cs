using Microsoft.Extensions.Logging.Abstractions;
using Slotter.Authentication;
using static Slotter.Tests.Authorization.AccessControlFixture;

namespace Slotter.Tests.Authentication;

public class LdapAuthenticatorTests
{
    private readonly FakeLdapDirectory _directory = new();

    private readonly LdapOptions _options = new()
    {
        Enabled = true,
        Host = "ldap.example.org",
        AttributeMapping = new LdapAttributeMapping { Attributes = { ["student-number"] = "employeeNumber" } },
    };

    public LdapAuthenticatorTests() =>
        _directory.Add("jdoe", "Directory-1", new Dictionary<string, string?>
        {
            ["givenName"] = "Jane", ["sn"] = "Doe", ["mail"] = "jdoe@example.org", ["employeeNumber"] = "4711", ["memberOf"] = "cn=lab",
        });

    private LdapAuthenticator Authenticator() =>
        new(new StaticOptionsMonitor<LdapOptions>(_options), _directory, NullLogger<LdapAuthenticator>.Instance);

    [Theory]
    [InlineData("jdoe")]
    [InlineData("jdoe@example.org")]
    [InlineData(" JDOE ")]
    public async Task Finds_the_user_by_id_or_email_and_maps_attributes(string login)
    {
        var result = await Authenticator().AuthenticateAsync(login, "Directory-1");

        Assert.Equal(LdapAuthStatus.Succeeded, result.Status);
        Assert.Equal(("jdoe", "Jane", "Doe", "jdoe@example.org"), (result.User!.UserName, result.User.FirstName, result.User.LastName, result.User.Email));
        Assert.Equal("4711", result.User.Attributes["student-number"]);
    }

    [Fact]
    public async Task Rejects_wrong_password_unknown_user_and_empty_input()
    {
        var authenticator = Authenticator();

        Assert.Equal(LdapAuthStatus.InvalidCredentials, (await authenticator.AuthenticateAsync("jdoe", "wrong")).Status);
        Assert.Equal(LdapAuthStatus.InvalidCredentials, (await authenticator.AuthenticateAsync("jdoe", "")).Status);
        Assert.Equal(LdapAuthStatus.InvalidCredentials, (await authenticator.AuthenticateAsync(" ", "Directory-1")).Status);
        Assert.Equal(LdapAuthStatus.UserNotFound, (await authenticator.AuthenticateAsync("nobody", "Directory-1")).Status);
    }

    [Fact]
    public async Task Checks_the_required_group()
    {
        _options.RequiredGroup = "cn=staff";
        Assert.Equal(LdapAuthStatus.NotInRequiredGroup, (await Authenticator().AuthenticateAsync("jdoe", "Directory-1")).Status);

        _options.RequiredGroup = "CN=LAB";
        Assert.Equal(LdapAuthStatus.Succeeded, (await Authenticator().AuthenticateAsync("jdoe", "Directory-1")).Status);
    }

    [Fact]
    public async Task Reports_disabled_and_unreachable_directories()
    {
        _directory.Down = true;
        Assert.Equal(LdapAuthStatus.Error, (await Authenticator().AuthenticateAsync("jdoe", "Directory-1")).Status);

        _options.Enabled = false;
        Assert.False(Authenticator().IsEnabled);
        Assert.Equal(LdapAuthStatus.Disabled, (await Authenticator().AuthenticateAsync("jdoe", "Directory-1")).Status);
    }

    [Fact]
    public void Filter_escapes_the_login_and_combines_the_configured_filter()
    {
        _options.Filter = "(objectClass=person)";
        Assert.Equal(@"(&(objectClass=person)(|(uid=a\2a\28b\29\5c)(mail=a\2a\28b\29\5c)))", LdapAuthenticator.Filter(_options, "a*(b)\\"));

        _options.Filter = "";
        _options.AttributeMapping.Email = "";
        Assert.Equal("(uid=jdoe)", LdapAuthenticator.Filter(_options, " jdoe "));
    }
}
