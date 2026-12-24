using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Slotter.Authorization;
using Slotter.Payments;
using Slotter.Resources;
using Slotter.Statistics;
using Slotter.Tests.Web;

namespace Slotter.Tests.Statistics;

/// <summary>CSV export of the counted bookings, its query parameters and the download endpoint (usage-statistics, usage-statistics-ui).</summary>
public sealed class StatisticsExportTests : IAsyncLifetime
{
    private readonly SlotterWebFactory _app = new();
    private readonly ServiceProvider _services;
    private readonly CultureInfo _culture = CultureInfo.CurrentUICulture;

    public StatisticsExportTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLocalization();
        _services = services.BuildServiceProvider();
    }

    /// <summary>The first account becomes administrator; the accounts of the tests come after it.</summary>
    public async Task InitializeAsync() => await _app.CreateUserAsync("admin");

    public async Task DisposeAsync()
    {
        CultureInfo.CurrentUICulture = _culture;
        await _services.DisposeAsync();
        await _app.DisposeAsync();
    }

    private static readonly StatisticsDimension[] Dimensions =
    [
        new("attribute:terms", DimensionKind.Attribute, "Terms", IsCheckbox: true),
        new("user:department", DimensionKind.User, "Department"),
        new("option:1", DimensionKind.Option, "Nozzle"),
    ];

    private static StatisticsExport Export() => new(new DateOnly(2027, 1, 4), new DateOnly(2027, 1, 10), Dimensions,
    [
        new(new StatisticsBooking(1, 1, new DateTime(2027, 1, 4, 13, 0, 0), new DateTime(2027, 1, 4, 14, 30, 0), 15m,
                new Dictionary<string, BookingDimensionValue>
                {
                    ["attribute:terms"] = new("true", "true"),
                    ["user:department"] = new("Physics; \"lab\"", "Physics; \"lab\""),
                }),
            "Laser cutter", "Workshop, east", PaymentStatus.Paid),
    ]);

    private string Write(string culture)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
        return StatisticsCsv.Write(Export(), CultureInfo.GetCultureInfo(culture), _services.GetRequiredService<IStringLocalizer<AppStrings>>());
    }

    [Fact]
    public void English_csv_with_quoting_and_dimension_columns()
    {
        var lines = Write("en").Split("\r\n");

        Assert.Equal("Resource,Group,Start,End,Booked hours,Total price,Payment status,Terms,Department,Nozzle", lines[0]);
        Assert.Equal("Laser cutter,\"Workshop, east\",2027-01-04 13:00,2027-01-04 14:30,1.5,15.00,Paid,Yes,\"Physics; \"\"lab\"\"\",", lines[1]);
        Assert.Equal("", lines[2]);
    }

    [Theory]
    [InlineData("=HYPERLINK(\"x\")", "'=HYPERLINK(\"x\")")]
    [InlineData("+1", "'+1")]
    [InlineData("-1", "'-1")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("Physics", "Physics")]
    [InlineData("", "")]
    public void Text_that_a_spreadsheet_would_run_gets_an_apostrophe(string value, string expected) =>
        Assert.Equal(expected, StatisticsCsv.Text(value));

    [Fact]
    public void German_csv_uses_semicolon_and_decimal_comma()
    {
        var lines = Write("de").Split("\r\n");

        Assert.StartsWith("Ressource;Gruppe;Beginn;Ende;Gebuchte Stunden;Gesamtpreis;Zahlungsstatus;", lines[0]);
        Assert.Equal("Laser cutter;Workshop, east;2027-01-04 13:00;2027-01-04 14:30;1,5;15,00;Bezahlt;Ja;\"Physics; \"\"lab\"\"\";", lines[1]);
    }

    [Fact]
    public void Url_round_trip_and_invalid_values_ignored()
    {
        var query = new StatisticsQuery(new DateOnly(2027, 1, 4), new DateOnly(2027, 1, 10), new StatisticsScope(3),
            new Dictionary<string, IReadOnlyList<string?>> { ["user:department"] = ["Physics & Co", null] });

        var url = StatisticsUrl.Format(query, "option:1");
        var parsed = StatisticsUrl.Parse(new Uri("https://x" + "/statistics" + url).Query.TrimStart('?').Split('&')
            .Select(p => p.Split('=', 2)).Select(p => (p[0], Uri.UnescapeDataString(p[1]))), out var breakdown);
        var scopeResource = StatisticsUrl.Parse([("resource", "7"), ("group", "3"), ("from", "2027-13-01"), ("f", "novalue")]);

        Assert.Equal("?from=2027-01-04&to=2027-01-10&group=3&breakdown=option%3A1&f=user%3Adepartment%3DPhysics%20%26%20Co&f=user%3Adepartment%3D", url);
        Assert.Equal((query.From, query.To, 3, "option:1"), (parsed.From, parsed.To, parsed.Scope!.GroupId, breakdown));
        Assert.Equal(["Physics & Co", null], parsed.Filters!["user:department"]);
        Assert.Equal((7, (DateOnly?)null, (IReadOnlyDictionary<string, IReadOnlyList<string?>>?)null),
            (scopeResource.Scope!.ResourceId, scopeResource.From, scopeResource.Filters));
        Assert.Equal("", StatisticsUrl.Format(new StatisticsQuery(), null));
        Assert.Equal("statistics-2027-01-04-2027-01-10.csv", StatisticsCsv.FileName(new DateOnly(2027, 1, 4), new DateOnly(2027, 1, 10)));
    }

    [Fact]
    public async Task Endpoint_downloads_csv_for_holders_only()
    {
        var client = await _app.SignedInClientAsync("analyst", Permissions.ViewStatistics);
        var other = await _app.SignedInClientAsync("staff", Permissions.ManageResources);

        var response = await client.GetAsync($"{StatisticsEndpoints.ExportPath}?from=2027-01-04&to=2027-01-10");
        var invalid = await client.GetAsync($"{StatisticsEndpoints.ExportPath}?from=2027-01-10&to=2027-01-04");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("statistics-2027-01-04-2027-01-10.csv", response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        Assert.StartsWith("Resource,Group,Start", Encoding.UTF8.GetString(bytes[3..]));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var denied = await other.GetAsync(StatisticsEndpoints.ExportPath);
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
        Assert.Contains("/account/access-denied", denied.Headers.Location!.ToString());
    }
}
