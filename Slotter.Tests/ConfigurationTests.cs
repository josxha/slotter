using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slotter.Authorization;
using Slotter.Configuration;
using Slotter.Data;
using Slotter.OpeningHours;

namespace Slotter.Tests;

public class ConfigurationTests
{
    private static ServiceProvider Build(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        return new ServiceCollection().AddAppSettings(configuration).BuildServiceProvider();
    }

    [Fact]
    public void Defaults_bind()
    {
        using var sp = Build([]);
        Assert.Equal("Europe/Berlin", sp.GetRequiredService<IOptions<OpeningHoursOptions>>().Value.TimeZone);
        Assert.Empty(sp.GetRequiredService<IOptions<AuthorizationSettings>>().Value.Administrators);
    }

    [Fact]
    public void Sections_bind()
    {
        using var sp = Build(new()
        {
            ["OpeningHours:TimeZone"] = "Europe/Zurich",
            ["Authorization:Administrators:0:UserName"] = "jdoe",
            ["Authorization:Administrators:1:UserName"] = "admin@example.org",
            ["Authorization:Administrators:1:LoginMethod"] = "Password",
        });
        Assert.Equal("Europe/Zurich", sp.GetRequiredService<IOptions<OpeningHoursOptions>>().Value.TimeZone);
        var admins = sp.GetRequiredService<IOptions<AuthorizationSettings>>().Value.Administrators;
        Assert.Equal(("jdoe", LoginMethod.Ldap), (admins[0].UserName, admins[0].LoginMethod));
        Assert.Equal(("admin@example.org", LoginMethod.Password), (admins[1].UserName, admins[1].LoginMethod));
    }

    [Fact]
    public void Unknown_time_zone_fails_validation()
    {
        using var sp = Build(new() { ["OpeningHours:TimeZone"] = "Mars/Olympus" });
        Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<OpeningHoursOptions>>().Value);
    }
}
