using Bunit;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Components.Pages.Statistics;
using Slotter.Data;

namespace Slotter.Tests.Components;

/// <summary>The statistics page: period, scope, table, charts, filters in the URL (usage-statistics-ui).</summary>
public sealed class StatisticsPageTests : PageTestContext
{
    private ApplicationUser _admin = null!;
    private int _printers, _prusa, _laser;
    private ResourceOption _nozzle = null!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _admin = await SignInAsync("admin", [.. Permissions.All]);
        _printers = (await WithAsync<ResourceGroupService, ResourceResult>(s => s.SaveAsync(User, new ResourceGroup { Name = "3D printers" }))).Id!.Value;
        var option = await WithAsync<ResourceOptionService, ResourceResult>(s => s.SaveAsync(User, new ResourceOption
        {
            Name = "Nozzle", Values = [new ResourceOptionValue { Name = "0.4 mm" }, new ResourceOptionValue { Name = "0.6 mm" }],
        }));
        _nozzle = (await WithAsync<ResourceOptionService, ResourceOption?>(s => s.GetAsync(option.Id!.Value)))!;
        _prusa = await ResourceAsync("Prusa MK4", r =>
        {
            r.GroupId = _printers;
            r.Options = [new ResourceOptionAssignment { OptionId = _nozzle.Id }];
        });
        await ResourceAsync("Bambu X1", r => r.GroupId = _printers);
        _laser = await ResourceAsync("Laser cutter");
    }

    /// <summary>Books on the previous Monday (arranged with the clock set back), so the bookings lie in the default period.</summary>
    private async Task BookLastWeekAsync()
    {
        var day = Monday.AddDays(-7);
        Clock.SetLocal(day.AddHours(9));
        await BookAsync(_admin, _laser, day.AddHours(13), day.AddHours(14));
        foreach (var (value, hours) in new[] { ("0.4 mm", 2), ("0.6 mm", 1) })
        {
            var request = new BookingRequest(_admin.Id, day.AddHours(14), day.AddHours(14 + hours), _prusa,
                [_nozzle.Values.Single(v => v.Name == value).Id]);
            var result = await WithAsync<BookingService, BookingResult>(s => s.CreateAsync(User, request));
            Assert.True(result.Succeeded, string.Join(", ", result.Problems));
            day = day.AddDays(1);
        }

        Clock.SetLocal(Monday.AddHours(9));
    }

    private static List<string> Rows(IRenderedComponent<StatisticsPage> page, string testId) =>
        page.FindAll($"[data-testid='{testId}']").Select(r => string.Join("|", r.Children.Select(c => c.TextContent.Trim()))).ToList();

    [Fact]
    public async Task Table_with_group_sums_total_and_charts()
    {
        await BookLastWeekAsync();

        var page = RenderPage<StatisticsPage>();

        page.WaitForAssertion(() => Assert.Equal(
            ["Bambu X1|0|0|$0.00", "Prusa MK4|2|3|$15.00", "Laser cutter|1|1|$5.00"],
            Rows(page, "statistics-row").Select(r => r.Replace("€", "$"))));
        Assert.Equal(["3D printers|2|3", "No group|1|1"], Rows(page, "statistics-sum").Select(r => string.Join("|", r.Split('|')[..3])));
        Assert.StartsWith("Total|3|4", Rows(page, "statistics-total").Single());
        Assert.Equal(["Booked hours over time", "Booked hours per weekday", "Nozzle"],
            page.FindAll("[data-testid='statistics-chart']").Select(c => c.GetAttribute("data-title")!));
        Assert.Contains("0.4 mm|1|2", Rows(page, "statistics-chart-value"));
        Assert.EndsWith("/statistics/export?from=2026-12-06&to=2027-01-04", page.Find("a[download]").GetAttribute("href"));
    }

    [Fact]
    public async Task Scope_group_is_kept_in_the_url()
    {
        await BookLastWeekAsync();
        var page = RenderPage<StatisticsPage>();
        page.WaitForAssertion(() => Assert.Equal(3, Rows(page, "statistics-row").Count));

        await SelectAsync(page, "Scope", "Group: 3D printers");

        Assert.Contains($"group={_printers}", Navigation.Uri);
        page.WaitForAssertion(() => Assert.Equal(["Bambu X1", "Prusa MK4"], Rows(page, "statistics-row").Select(r => r.Split('|')[0])));
    }

    [Fact]
    public async Task Filter_from_the_url_is_shown_and_removable()
    {
        await BookLastWeekAsync();
        Navigation.NavigateTo($"statistics?f=option%3A{_nozzle.Id}%3D0.4%20mm&breakdown=option%3A{_nozzle.Id}&group=999");

        var page = RenderPage<StatisticsPage>();

        page.WaitForAssertion(() => Assert.Equal("Nozzle: 0.4 mm", page.Find("[data-testid='statistics-filter']").TextContent.Trim()));
        Assert.StartsWith("Total|1|2", Rows(page, "statistics-total").Single());
        Assert.Equal(3, Rows(page, "statistics-row").Count);

        await page.InvokeAsync(() => page.Find("[data-testid='statistics-filter'] button").ClickAsync(new()));

        Assert.DoesNotContain("f=", Navigation.Uri);
        page.WaitForAssertion(() => Assert.StartsWith("Total|3|4", Rows(page, "statistics-total").Single()));
    }

    [Fact]
    public void Invalid_period_shows_a_message()
    {
        Navigation.NavigateTo("statistics?from=2027-01-10&to=2027-01-01");

        var page = RenderPage<StatisticsPage>();

        page.WaitForAssertion(() => Assert.Equal("The start date must not be after the end date",
            page.Find("[data-testid='statistics-invalid-period']").TextContent.Trim()));
        Assert.Empty(page.FindAll("[data-testid='statistics-table']"));
    }

    [Fact]
    public void Too_long_period_shows_a_message()
    {
        Navigation.NavigateTo("statistics?from=2010-01-01&to=2027-01-01");

        var page = RenderPage<StatisticsPage>();

        page.WaitForAssertion(() => Assert.Equal("The period must not be longer than 10 years",
            page.Find("[data-testid='statistics-invalid-period']").TextContent.Trim()));
    }

    [Fact]
    public void No_bookings_message_instead_of_charts()
    {
        var page = RenderPage<StatisticsPage>();

        page.WaitForAssertion(() => Assert.Equal("No bookings in this period", page.Find("[data-testid='statistics-empty']").TextContent.Trim()));
        Assert.Empty(page.FindAll("[data-testid='statistics-chart']"));
    }

    [Fact]
    public void Line_chart_thins_out_axis_labels_but_lists_all_values()
    {
        var values = Enumerable.Range(0, 30).Select(i => ($"L{i:00}", (decimal)i, (int?)null)).ToList();

        var chart = Context.Render<StatisticsChart>(p => p
            .Add(c => c.Title, "Over time").Add(c => c.Type, MudBlazor.ChartType.Line).Add(c => c.LabelHeader, "Day").Add(c => c.Values, values));

        var axis = chart.FindAll("svg text").Select(t => t.TextContent.Trim()).Where(t => t.StartsWith('L')).ToList();
        Assert.Equal(["L00", "L04", "L08", "L12", "L16", "L20", "L24", "L28"], axis);
        Assert.Equal(30, chart.FindAll("[data-testid='statistics-chart-value']").Count);
    }
}
