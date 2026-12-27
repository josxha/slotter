using System.Globalization;
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.OpeningHours;
using Slotter.Resources;
using Slotter.Statistics;
using Slotter.Users;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Usage statistics through <see cref="UsageStatisticsService"/>. The caller is the administrator unless a step names one. "The period" is
/// the default period (the 30 days that end today, Monday 2030-01-14); bookings "in the period" are on Monday 2030-01-07 and the days
/// after it, from 13:00. Resources of this feature are open around the clock, so bookings may cross midnight.
/// </summary>
[Binding]
[Scope(Feature = "usage-statistics")]
public sealed class UsageStatisticsSteps(SlotterDriver driver)
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");
    private const string Department = "user:department";

    private StatisticsQuery _query = new();
    private StatisticsResult? _result;
    private string? _csv;
    private int? _alwaysOpen;

    private UsageStatistics Stats => _result?.Value ?? throw new InvalidOperationException($"No statistics: {_result?.Problem}");

    private static DateOnly Date(string value) => DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateTime Time(string value) => DateTime.ParseExact(value, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    private void DefineDepartment()
    {
        if (!driver.HasServerStarted)
        {
            driver.Configure("Users:Attributes:0:Key", "department");
            driver.Configure("Users:Attributes:0:Label", "Department");
            driver.Configure("Users:Attributes:0:Statistics", "true");
        }
    }

    private async Task<int> ResourceAsync(string name, Action<Resource>? configure = null)
    {
        _alwaysOpen ??= await driver.CreateScheduleAsync(new OpeningHoursSchedule
        {
            Name = "Always",
            WeeklyWindows = [.. Enum.GetValues<DayOfWeek>().Select(d => new WeeklyTimeWindow { DayOfWeek = d, StartMinute = 0, EndMinute = 24 * 60 })],
        });
        return await driver.CreateResourceAsync(name, configure: r =>
        {
            r.DefaultScheduleId = _alwaysOpen.Value;
            configure?.Invoke(r);
        });
    }

    private async Task<ApplicationUser> UserAsync(string userName, string? department = null)
    {
        var user = driver.HasUser(userName) ? driver.User(userName) : await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        if (department is not null)
        {
            await using var db = await driver.DbAsync();
            db.UserAttributeValues.Add(new UserAttributeValue { UserId = user.Id, Key = "department", Value = department });
            await db.SaveChangesAsync();
        }

        return user;
    }

    /// <summary>Books <paramref name="hours"/> of <paramref name="resource"/> from 13:00 on <paramref name="day"/> days after 2030-01-07.</summary>
    private async Task<int> BookAsync(string resource, double hours, int day = 0, string userName = "jdoe", IReadOnlyList<int>? values = null)
    {
        await UserAsync(userName);
        await ResourceAsync(resource);
        var start = driver.Day(-7 + day, 13);
        return await driver.BookAsync(userName, resource, start, start.AddHours(hours), valueIds: values);
    }

    private async Task RequestAsync(StatisticsQuery query, ClaimsPrincipal? actor = null)
    {
        _query = query;
        actor ??= await driver.AdministratorAsync();
        _result = await driver.WithAsync<UsageStatisticsService, StatisticsResult>(s => s.GetAsync(actor, query, English));
    }

    private ResourceStatistics Row(string name) => Stats.Resources.Single(r => r.Name == name);

    private StatisticsDimension Dimension(string label) => Stats.Dimensions.Single(d => d.Label == label || d.Label.StartsWith(label + " (", StringComparison.Ordinal));

    // --- Permission ---

    [When(@"^""(\w+)"" requests statistics for the last 30 days$")]
    public async Task UserRequests(string userName) => await RequestAsync(new StatisticsQuery(), driver.Principal(userName));

    [Then(@"^the request is rejected$")]
    public void Rejected() => Assert.Equal(StatisticsProblem.NotPermitted, _result!.Problem);

    [Given(@"^""(\w+)"" holds ""View statistics"" and ""([^""]+)"" is bookable only by role ""([^""]+)"", which ""\1"" does not hold$")]
    public async Task OnlyRole(string userName, string resource, string role)
    {
        await driver.CreateUserAsync(userName, [Permissions.ViewStatistics], act: false);
        await driver.CreateRoleAsync(role, [Permissions.BookResources]);
        await driver.CreateResourceAsync(resource, accessRoles: [role]);
    }

    [Then(@"^the statistics contain ""([^""]+)""$")]
    public void Contains(string resource) => Assert.Contains(resource, Stats.Resources.Select(r => r.Name));

    // --- Counted bookings and period ---

    [Given(@"^two bookings of ""([^""]+)"" in the period, one of them cancelled$")]
    public async Task OneCancelled(string resource)
    {
        await BookAsync(resource, 1);
        var cancelled = await BookAsync(resource, 1, day: 1);
        // Bookings that ended cannot be cancelled; cancel before the start.
        await driver.Server.AtAsync(driver.Day(-7, 9), () => driver.CancelBookingAsync(cancelled));
    }

    [Given(@"^a booking of ""([^""]+)"" from (\d{4}-\d\d-\d\d \d\d:\d\d) to (\d{4}-\d\d-\d\d \d\d:\d\d)$")]
    public async Task BookingFromTo(string resource, string start, string end)
    {
        await UserAsync("jdoe");
        await ResourceAsync(resource);
        await driver.BookAsync("jdoe", resource, Time(start), Time(end));
    }

    [When(@"^statistics are requested for the period$")]
    public Task ForThePeriod() => RequestAsync(new StatisticsQuery());

    [When(@"^statistics are requested from (\d{4}-\d\d-\d\d) to (\d{4}-\d\d-\d\d)$")]
    public Task FromTo(string from, string to) => RequestAsync(new StatisticsQuery(Date(from), Date(to)));

    [When(@"^statistics are requested for a period of (\d+) days$")]
    public Task Days(int days) => RequestAsync(new StatisticsQuery(DateOnly.FromDateTime(driver.Server.Today).AddDays(1 - days), null));

    [When(@"^statistics are requested without a period$")]
    public Task WithoutPeriod() => RequestAsync(new StatisticsQuery());

    [When(@"^statistics are requested for ""([^""]+)""$")]
    public Task ForResource(string resource) => RequestAsync(new StatisticsQuery(Scope: new StatisticsScope(ResourceId: driver.Resource(resource))));

    [When(@"^statistics are requested for scope ""([^""]+)""$")]
    public async Task ForGroup(string group) => await RequestAsync(new StatisticsQuery(Scope: new StatisticsScope(await driver.GroupAsync(group))));

    [When(@"^statistics are requested with filter ""Department"" = ""([^""]+)""$")]
    public Task Filtered(string value) =>
        RequestAsync(new StatisticsQuery(Filters: new Dictionary<string, IReadOnlyList<string?>> { [Department] = [value] }));

    [Given(@"^today is (\d{4}-\d\d-\d\d)$")]
    public void Today(string day) => driver.Server.SetLocal(Date(day).ToDateTime(new TimeOnly(9, 0)));

    [Then(@"^the period is (\d{4}-\d\d-\d\d) to (\d{4}-\d\d-\d\d)$")]
    public void Period(string from, string to) => Assert.Equal((Date(from), Date(to)), (Stats.From, Stats.To));

    [Then(@"^the request is rejected because the from date is after the to date$")]
    public void InvalidPeriod() => Assert.Equal(StatisticsProblem.InvalidPeriod, _result!.Problem);

    [Then(@"^the request is rejected because the period is longer than 10 years$")]
    public void PeriodTooLong() => Assert.Equal(StatisticsProblem.PeriodTooLong, _result!.Problem);

    // --- Measures ---

    [Then(@"^""([^""]+)"" has (\d+) bookings?$")]
    public void HasBookings(string resource, int count) => Assert.Equal(count, Row(resource).Measures.Bookings);

    [Then(@"^""([^""]+)"" has (\d+) bookings? with ([\d.]+) booked hours$")]
    public void HasBookingsHours(string resource, int count, decimal hours) =>
        Assert.Equal((count, hours), (Row(resource).Measures.Bookings, Row(resource).Measures.Hours));

    [Then(@"^""([^""]+)"" has (\d+) bookings?, ([\d.]+) booked hours and revenue ([\d.]+)$")]
    public void HasAll(string resource, int count, decimal hours, decimal revenue) =>
        Assert.Equal(new StatisticsMeasures(count, hours, revenue), Row(resource).Measures);

    [Given(@"^""([^""]+)"" costs ([\d.]+) per hour and has bookings of ([\d.]+) and ([\d.]+) hours in the period, one paid and one not$")]
    public async Task Priced(string resource, decimal price, double first, double second)
    {
        await ResourceAsync(resource, r => (r.Price, r.PriceUnit) = (price, PriceUnit.Hour));
        var paid = await BookAsync(resource, first);
        await BookAsync(resource, second, day: 1);
        var admin = await driver.AdministratorAsync();
        Assert.True((await driver.WithAsync<BookingService, BookingResult>(s => s.SetPaidAsync(admin, paid, true))).Succeeded);
    }

    [Given(@"^""([^""]+)"" has no booking in the period$")]
    public async Task Unused(string resource)
    {
        await ResourceAsync(resource);
        await BookAsync("Laser cutter", 1);
    }

    [Given(@"^""([^""]+)"" with (\d+) booked hours and ""([^""]+)"" with (\d+) booked hours are in group ""([^""]+)""$")]
    public async Task InGroup(string first, int firstHours, string second, int secondHours, string group)
    {
        var id = await driver.GroupAsync(group);
        await ResourceAsync(first, r => r.GroupId = id);
        await ResourceAsync(second, r => r.GroupId = id);
        await BookAsync(first, firstHours);
        await BookAsync(second, secondHours);
    }

    [Then(@"^""([^""]+)"" has (\d+) booked hours$")]
    public void GroupHours(string group, decimal hours) => Assert.Equal(hours, Stats.Groups.Single(g => g.Name == group).Measures.Hours);

    // --- Over time and weekdays ---

    [Given(@"^bookings of ""([^""]+)"" with (\d+) hours on (\d{4}-\d\d-\d\d) and (\d+) hours on (\d{4}-\d\d-\d\d)$")]
    public async Task OnDays(string resource, int firstHours, string first, int secondHours, string second)
    {
        await UserAsync("jdoe");
        await ResourceAsync(resource);
        foreach (var (hours, day) in new[] { (firstHours, first), (secondHours, second) })
        {
            var start = Date(day).ToDateTime(new TimeOnly(13, 0));
            await driver.BookAsync("jdoe", resource, start, start.AddHours(hours));
        }
    }

    [Given(@"^bookings of ""([^""]+)"" with (\d+) hours on Monday (\d{4}-\d\d-\d\d) and (\d+) hour on Monday (\d{4}-\d\d-\d\d)$")]
    public Task OnMondays(string resource, int firstHours, string first, int secondHours, string second) =>
        OnDays(resource, firstHours, first, secondHours, second);

    [Then(@"^the booked hours per day are ([\d, and]+)$")]
    public void PerDay(string list)
    {
        Assert.Equal(StatisticsInterval.Day, Stats.Interval);
        Assert.Equal(list.Replace(" and ", ", ").Split(", ").Select(decimal.Parse), Stats.OverTime.Select(v => v.Hours));
    }

    [Then(@"^the booked hours are given per week$")]
    public void PerWeek()
    {
        Assert.Equal(StatisticsInterval.Week, Stats.Interval);
        Assert.All(Stats.OverTime, v => Assert.Equal(DayOfWeek.Monday, v.Start.DayOfWeek));
    }

    [Then(@"^Monday has (\d+) booked hours and the other weekdays 0$")]
    public void Monday(decimal hours) => Assert.Equal([hours, 0, 0, 0, 0, 0, 0], Stats.PerWeekday);

    // --- Dimensions ---

    [Given(@"^group ""([^""]+)"" has field ""([^""]+)"" and group ""([^""]+)"" has field ""([^""]+)""$")]
    public async Task GroupFields(string group, string field, string otherGroup, string otherField)
    {
        foreach (var (name, label) in new[] { (group, field), (otherGroup, otherField) })
        {
            var id = await driver.GroupAsync(name);
            var admin = await driver.AdministratorAsync();
            await driver.WithAsync<ResourceGroupService, ResourceResult>(async s =>
            {
                var stored = (await s.GetAsync(id))!;
                stored.FieldAssignments = [BookingFieldAssignment.New(new BookingField { Name = label, Label = label, Type = BookingAttributeType.Select, Choices = ["A", "B"] })];
                var result = await s.SaveAsync(admin, stored);
                Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
                return result;
            });
            await ResourceAsync($"{name} resource", r => r.GroupId = id);
        }
    }

    /// <summary>Select field <paramref name="label"/> with the choices "Invoice" and "Internal team", assigned to each group; each group gets "&lt;group&gt; resource".</summary>
    private Task<int> SharedFieldAsync(string label, params string[] groups) => NamedFieldAsync(label, label, groups);

    /// <summary>Like <see cref="SharedFieldAsync(string, string[])"/>, with the name <paramref name="name"/>.</summary>
    private async Task<int> NamedFieldAsync(string name, string label, params string[] groups)
    {
        var admin = await driver.AdministratorAsync();
        var saved = await driver.WithAsync<BookingFieldService, ResourceResult>(s =>
            s.SaveAsync(admin, new BookingField { Name = name, Label = label, Type = BookingAttributeType.Select, Choices = ["Invoice", "Internal team"] }));
        Assert.True(saved.Succeeded, string.Join(", ", saved.Errors.Select(e => e.Code)));
        foreach (var group in groups)
        {
            var id = await driver.GroupAsync(group);
            await driver.WithAsync<ResourceGroupService, ResourceResult>(async s =>
            {
                var stored = (await s.GetAsync(id))!;
                stored.FieldAssignments.Add(new BookingFieldAssignment { FieldId = saved.Id!.Value });
                var result = await s.SaveAsync(admin, stored);
                Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
                return result;
            });
            await ResourceAsync($"{group} resource", r => r.GroupId = id);
        }

        return saved.Id!.Value;
    }

    [Given(@"^the field ""([^""]+)"" is assigned to groups ""([^""]+)"" and ""([^""]+)"", and a booking of each group has ""\1"" = ""([^""]+)"" in the period$")]
    public async Task SharedFieldBookings(string label, string group, string otherGroup, string value)
    {
        var field = await SharedFieldAsync(label, group, otherGroup);
        await UserAsync("jdoe");
        var day = 0;
        foreach (var name in new[] { group, otherGroup })
        {
            var start = driver.Day(-7 + day++, 13);
            var request = new BookingRequest(driver.User("jdoe").Id, start, start.AddHours(1), driver.Resource($"{name} resource"), [],
                Fields: new Dictionary<string, string?> { [BookingFieldRules.KeyPrefix + field] = value });
            BookingResult? result = null;
            await driver.Server.AtAsync(start.AddDays(-1), async () =>
                result = await driver.WithAsync<BookingService, BookingResult>(s => s.CreateAsync(driver.Principal("jdoe"), request)));
            Assert.True(result!.Succeeded, string.Join(", ", result.Problems));
        }
    }

    [Then(@"^""([^""]+)"" is one dimension with ""([^""]+)"" with (\d+) bookings$")]
    public void OneDimension(string label, string value, int count)
    {
        var dimension = Assert.Single(Stats.Dimensions, d => d.Label == label);
        Assert.Equal([(value, count)], Stats.Breakdowns[dimension.Key].Select(v => (v.Label ?? "", v.Bookings)));
    }

    [Given(@"^group ""([^""]+)"" has the field ""([^""]+)"" and group ""([^""]+)"" has the field ""([^""]+)"", both with the label ""([^""]+)""$")]
    public async Task SameLabel(string group, string name, string otherGroup, string otherName, string label)
    {
        await NamedFieldAsync(name, label, group);
        await NamedFieldAsync(otherName, label, otherGroup);
    }

    private readonly List<(string Resource, int Option)> _optionResources = [];

    [Given(@"^""([^""]+)"" uses the option ""([^""]+)"" and ""([^""]+)"" uses the option ""([^""]+)"" with the display name ""([^""]+)""$")]
    public async Task OptionsWithSameShownName(string resource, string option, string otherResource, string otherOption, string displayName)
    {
        foreach (var (r, o, shown) in new[] { (resource, option, (string?)null), (otherResource, otherOption, displayName) })
        {
            var id = await driver.OptionAsync(o, new ResourceOptionValue { Name = "PLA" }, new ResourceOptionValue { Name = "PETG" });
            if (shown is not null)
            {
                var admin = await driver.AdministratorAsync();
                await driver.WithAsync<ResourceOptionService, ResourceResult>(async s =>
                {
                    var stored = (await s.GetAsync(id))!;
                    stored.DisplayName = shown;
                    var result = await s.SaveAsync(admin, stored);
                    Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
                    return result;
                });
            }

            await ResourceAsync(r, x => x.Options = [new ResourceOptionAssignment { OptionId = id }]);
            _optionResources.Add((r, id));
        }
    }

    [Given(@"^a booking of each has ""([^""]+)"" in the period$")]
    public async Task BookingOfEach(string value)
    {
        var day = 0;
        foreach (var (resource, option) in _optionResources)
        {
            var values = (await driver.WithAsync<ResourceOptionService, ResourceOption?>(s => s.GetAsync(option)))!.Values;
            await BookAsync(resource, 1, day: day++, values: [values.Single(v => v.Name == value).Id]);
        }
    }

    [Then(@"^the dimensions are ""([^""]+)"" and ""([^""]+)""$")]
    public void Dimensions(string first, string second) =>
        Assert.Equal([first, second], Stats.Dimensions.Where(d => d.Kind == DimensionKind.Field).Select(d => d.Label));

    [Given(@"^user attribute ""Student number"" that is not enabled for statistics$")]
    public async Task StudentNumber()
    {
        driver.Configure("Users:Attributes:0:Key", "student-number");
        driver.Configure("Users:Attributes:0:Label", "Student number");
        await ResourceAsync("Laser cutter");
    }

    [Then(@"^""([^""]+)"" is not a dimension$")]
    public void NotADimension(string label)
    {
        // The attribute is configured, so its absence comes from the statistics setting.
        Assert.Contains(driver.Server.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<Slotter.Users.UserAttributeOptions>>().Value.Attributes,
            a => a.Label == label);
        Assert.DoesNotContain(Stats.Dimensions, d => d.Label == label);
    }

    [Then(@"^""([^""]+)"" is a dimension and ""([^""]+)"" is not$")]
    public void IsDimension(string label, string other)
    {
        Dimension(label);
        Assert.DoesNotContain(Stats.Dimensions, d => d.Label.StartsWith(other, StringComparison.Ordinal));
    }

    [Given(@"^""([^""]+)"" has option ""([^""]+)"" and bookings of (\d+) hours with ""([^""]+)"" and (\d+) hours? with ""([^""]+)"" in the period$")]
    public async Task OptionBookings(string resource, string option, int firstHours, string first, int secondHours, string second)
    {
        var optionId = await driver.OptionAsync(option, new ResourceOptionValue { Name = first }, new ResourceOptionValue { Name = second });
        await ResourceAsync(resource, r => r.Options = [new ResourceOptionAssignment { OptionId = optionId }]);
        var values = (await driver.WithAsync<ResourceOptionService, ResourceOption?>(s => s.GetAsync(optionId)))!.Values;
        await BookAsync(resource, firstHours, values: [values.Single(v => v.Name == first).Id]);
        await BookAsync(resource, secondHours, day: 1, values: [values.Single(v => v.Name == second).Id]);
    }

    [Then(@"^dimension ""([^""]+)"" has ""([^""]+)"" with (\d+) bookings? and (\d+) hours? and ""([^""]+)"" with (\d+) bookings? and (\d+) hours?$")]
    public void DimensionValues(string label, string first, int firstCount, decimal firstHours, string second, int secondCount, decimal secondHours) =>
        Assert.Equal([(first, firstCount, firstHours), (second, secondCount, secondHours)],
            Stats.Breakdowns[Dimension(label).Key].Select(v => (v.Label ?? "", v.Bookings, v.Hours)));

    [Given(@"^user attribute ""Department"" enabled for statistics and bookings of ""(\w+)"" \(Department ""([^""]+)""\) and of a deleted account in the period$")]
    public async Task DeletedAccount(string userName, string department)
    {
        DefineDepartment();
        await UserAsync(userName, department);
        await BookAsync("Laser cutter", 1, userName: userName);
        await UserAsync("gone", "Biology");
        await BookAsync("Laser cutter", 1, day: 1, userName: "gone");
        var admin = await driver.AdministratorAsync();
        var gone = driver.User("gone").Id;
        Assert.True((await driver.WithAsync<UserAdminService, UserResult>(s => s.DeleteAsync(admin, gone, false))).Succeeded);
    }

    [Then(@"^dimension ""Department"" has ""([^""]+)"" with (\d+) booking and ""No value"" with (\d+) booking$")]
    public void WithNoValue(string value, int count, int noValue) =>
        Assert.Equal([(value, count), (null, noValue)], Stats.Breakdowns[Department].Select(v => (v.Label, v.Bookings)));

    [Given(@"^bookings by users of (\d+) departments in the period$")]
    public async Task Departments(int count)
    {
        DefineDepartment();
        for (var i = 1; i <= count; i++)
        {
            await UserAsync($"user{i}", $"Department {i}");
            await BookAsync("Laser cutter", 0.5, day: i - 12, userName: $"user{i}");
        }
    }

    [Then(@"^dimension ""Department"" has (\d+) departments and ""Other""$")]
    public void Other(int count)
    {
        var values = Stats.Breakdowns[Department];
        Assert.Equal(count, values.Count(v => !v.IsOther));
        Assert.True(values[^1].IsOther);
    }

    [Given(@"^bookings of ""([^""]+)"" by users of ""([^""]+)"" \((\d+) hours\) and ""([^""]+)"" \((\d+) hours?\) in the period$")]
    public async Task ByDepartments(string resource, string first, int firstHours, string second, int secondHours)
    {
        DefineDepartment();
        await UserAsync("anna", first);
        await UserAsync("ben", second);
        await BookAsync(resource, firstHours, userName: "anna");
        await BookAsync(resource, secondHours, day: 1, userName: "ben");
    }

    // --- Export ---

    [Given(@"^user attribute ""Department"" enabled for statistics and one counted booking of ""(\w+)""$")]
    public async Task OneBooking(string userName)
    {
        DefineDepartment();
        await UserAsync(userName, "Physics");
        await BookAsync("Laser cutter", 1, userName: userName);
    }

    [When(@"^the user exports the statistics$")]
    public async Task Exports()
    {
        var admin = await driver.AdministratorAsync();
        using var scope = driver.Server.Services.CreateScope();
        var export = await scope.ServiceProvider.GetRequiredService<UsageStatisticsService>().ExportAsync(admin, _query, English);
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = English;
        try
        {
            _csv = StatisticsCsv.Write(export.Value!, English, scope.ServiceProvider.GetRequiredService<IStringLocalizer<AppStrings>>());
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Then(@"^the file has one booking row with a ""([^""]+)"" column and no column with the name, user name or email of ""(\w+)""$")]
    public void FileColumns(string column, string userName)
    {
        var lines = _csv!.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.Contains(column, lines[0].Split(','));
        Assert.DoesNotContain(userName, _csv, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("example.org", _csv, StringComparison.OrdinalIgnoreCase);
    }
}
