using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slotter.Configuration;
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
    }

    [Fact]
    public void Sections_bind()
    {
        using var sp = Build(new()
        {
            ["OpeningHours:TimeZone"] = "Europe/Zurich",
        });
        Assert.Equal("Europe/Zurich", sp.GetRequiredService<IOptions<OpeningHoursOptions>>().Value.TimeZone);
    }

    [Fact]
    public void Unknown_time_zone_fails_validation()
    {
        using var sp = Build(new() { ["OpeningHours:TimeZone"] = "Mars/Olympus" });
        Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<OpeningHoursOptions>>().Value);
    }
}
