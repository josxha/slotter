using Microsoft.Extensions.DependencyInjection;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Bookables;
using Slotter.OpeningHours;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Opening hours through <see cref="OpeningHoursService"/>. Requests for opening hours go to the schedule the scenario arranged or
/// saved last. "a Monday" is today (Monday 2030-01-14).
/// </summary>
[Binding]
[Scope(Feature = "opening-hours")]
public sealed class OpeningHoursSteps(SlotterDriver driver, ServiceSteps service, ScenarioContext scenario)
{
    private const string Times = @"\d\d:\d\d–\d\d:\d\d";

    /// <summary>The schedule the scenario works on, unsaved until a step saves it.</summary>
    private OpeningHoursSchedule _schedule = new() { Name = "Lab" };
    private int? _id;
    private readonly List<OpeningHoursResult> _results = [];
    private List<DayOpeningHours> _days = [];
    private bool? _inside;

    // --- Helpers ---

    private static int Minute(string time) => (int)TimeSpan.Parse(time == "24:00" ? "1.00:00" : time, CultureInfo.InvariantCulture).TotalMinutes;

    private static IEnumerable<(int Start, int End)> Windows(string text) =>
        Regex.Matches(text, @"(\d\d:\d\d)–(\d\d:\d\d)").Select(m => (Minute(m.Groups[1].Value), Minute(m.Groups[2].Value)));

    private static DayOfWeek Day(string name) => Enum.Parse<DayOfWeek>(name.TrimEnd('s'), ignoreCase: true);

    private static DateOnly Date(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static OpeningHoursSchedule With(OpeningHoursSchedule schedule, DayOfWeek day, string windows)
    {
        schedule.WeeklyWindows.AddRange(Windows(windows).Select(w => new WeeklyTimeWindow { DayOfWeek = day, StartMinute = w.Start, EndMinute = w.End }));
        return schedule;
    }

    private static OpeningHoursException Exception(string reason, DateOnly start, DateOnly end, string? windows = null) => new()
    {
        Reason = reason,
        StartDate = start,
        EndDate = end,
        IsClosed = windows is null,
        Windows = windows is null ? [] : Windows(windows).Select(w => new ExceptionTimeWindow { StartMinute = w.Start, EndMinute = w.End }).ToList(),
    };

    private async Task<OpeningHoursResult> SaveAsync(OpeningHoursSchedule schedule)
    {
        var result = await driver.WithAsync<OpeningHoursService, OpeningHoursResult>(async s => await s.SaveAsync(await driver.AdministratorAsync(), schedule));
        _results.Add(result);
        if (result.Succeeded)
        {
            _id = result.Id;
            schedule.Id = result.Id!.Value;
        }

        return result;
    }

    /// <summary>Saves <paramref name="schedule"/> as arranged data: the save must succeed.</summary>
    private async Task<int> ArrangeAsync(OpeningHoursSchedule schedule, string? parent = null)
    {
        _schedule = schedule;
        _id = await driver.CreateScheduleAsync(schedule, parent);
        schedule.Id = _id.Value;
        return _id.Value;
    }

    /// <summary>The stored schedule <paramref name="name"/> (without parent navigation) for a change.</summary>
    private async Task<OpeningHoursSchedule> LoadAsync(string name)
    {
        var schedule = await driver.WithAsync<OpeningHoursService, OpeningHoursSchedule?>(s => s.GetAsync(driver.Schedule(name)));
        schedule!.ParentSchedule = null;
        return schedule;
    }

    private async Task RequestAsync(params DateOnly[] dates) => await RequestAsync(_id!.Value, dates);

    private async Task RequestAsync(int id, params DateOnly[] dates)
    {
        var schedule = await driver.WithAsync<OpeningHoursService, OpeningHoursSchedule?>(s => s.GetAsync(id));
        _days = dates.Select(d => OpeningHoursCalculator.GetDay(schedule!, d)).ToList();
    }

    private DateOnly Monday => DateOnly.FromDateTime(driver.Day(0, 0));

    private void ExpectRejected(string code)
    {
        Assert.NotEmpty(_results);
        Assert.All(_results, r => Assert.Contains(r.Errors, e => e.Code == code));
    }

    private static string Args(ScheduleIssue issue) => string.Join(" | ", issue.Args.Select(a => Convert.ToString(a, CultureInfo.InvariantCulture)));

    // --- Named schedules ---

    [When(@"^an authorized user creates the schedules ""(\w+)"" and ""(\w+)""$")]
    public async Task CreatesTwo(string first, string second)
    {
        await SaveAsync(new OpeningHoursSchedule { Name = first });
        await SaveAsync(new OpeningHoursSchedule { Name = second });
    }

    [Then(@"^both schedules exist and are listed$")]
    public async Task BothListed()
    {
        Assert.All(_results, r => Assert.True(r.Succeeded));
        var names = (await driver.WithAsync<OpeningHoursService, List<OpeningHoursSchedule>>(s => s.GetAllAsync())).Select(s => s.Name).ToList();
        Assert.Equal(["Building", "Lab"], names);
    }

    [Given(@"^a schedule named ""(\w+)"" exists$")]
    public Task NamedExists(string name) => ArrangeAsync(new OpeningHoursSchedule { Name = name });

    [When(@"^a user saves another schedule named ""([^""]+)""$")]
    public Task SavesAnother(string name) => SaveAsync(new OpeningHoursSchedule { Name = name });

    [Then(@"^the save is rejected with the message that the name is already in use$")]
    public void NameInUse() => ExpectRejected(ScheduleIssueCodes.NameDuplicate);

    [When(@"^a user saves a schedule with an empty or whitespace-only name$")]
    public async Task EmptyName()
    {
        await SaveAsync(new OpeningHoursSchedule { Name = "" });
        await SaveAsync(new OpeningHoursSchedule { Name = "   " });
    }

    [Then(@"^the save is rejected with the message that the name is required$")]
    public void NameRequired() => ExpectRejected(ScheduleIssueCodes.NameRequired);

    // --- Weekly windows ---

    [When(@"^a user sets (\w+) to (" + Times + @" and " + Times + @")$")]
    public Task Sets(string day, string windows) => SaveAsync(With(new OpeningHoursSchedule { Name = "Lab" }, Day(day), windows));

    [Then(@"^the schedule is open on Mondays from (\d\d:\d\d) to (\d\d:\d\d) and from (\d\d:\d\d) to (\d\d:\d\d) and closed in between$")]
    public async Task OpenTwice(string s1, string e1, string s2, string e2)
    {
        Assert.True(_results.Single().Succeeded);
        await RequestAsync(Monday);
        Assert.Equal([new TimeWindow(Minute(s1), Minute(e1)), new TimeWindow(Minute(s2), Minute(e2))], _days.Single().Windows);
    }

    [Given(@"^a schedule has windows only from Monday to Friday$")]
    public async Task MondayToFriday()
    {
        var schedule = new OpeningHoursSchedule { Name = "Lab" };
        for (var day = DayOfWeek.Monday; day <= DayOfWeek.Friday; day++)
        {
            With(schedule, day, "09:00–17:00");
        }

        await ArrangeAsync(schedule);
    }

    [When(@"^the opening hours of a Saturday are requested$")]
    public Task Saturday() => RequestAsync(Monday.AddDays(5));

    [Then(@"^the result is closed$")]
    public void Closed()
    {
        Assert.NotEmpty(_days);
        Assert.All(_days, d => Assert.True(d.IsClosed, $"{d.Date} is open: {string.Join(", ", d.Windows)}"));
    }

    [When(@"^a user saves (\w+) with (" + Times + @"(?: and " + Times + @")?)$")]
    public Task SavesDay(string day, string windows) => SaveAsync(With(new OpeningHoursSchedule { Name = "Lab" }, Day(day), windows));

    [Then(@"^the save is rejected with a message naming Tuesday and the overlapping windows$")]
    public void OverlapNamed()
    {
        var issue = Assert.Single(_results.Single().Errors);
        Assert.Equal(ScheduleIssueCodes.WindowsOverlap, issue.Code);
        Assert.Equal("Tuesday | 09:00–12:00 | 11:30–14:00", Args(issue));
    }

    [When(@"^a user saves a window (" + Times + @") or (" + Times + @")$")]
    public async Task SavesWindows(string first, string second)
    {
        await SaveAsync(With(new OpeningHoursSchedule { Name = "Lab" }, DayOfWeek.Monday, first));
        await SaveAsync(With(new OpeningHoursSchedule { Name = "Lab" }, DayOfWeek.Monday, second));
    }

    [Then(@"^the save is rejected with the message that the start must be before the end$")]
    public void StartBeforeEnd() => ExpectRejected(ScheduleIssueCodes.WindowStartNotBeforeEnd);

    [Then(@"^the window is accepted and Friday is open until the end of the day$")]
    public async Task UntilMidnight()
    {
        Assert.True(_results.Single().Succeeded);
        await RequestAsync(Monday.AddDays(4));
        Assert.Equal([new TimeWindow(18 * 60, TimeWindow.MinutesPerDay)], _days.Single().Windows);
    }

    // --- Local times ---

    [Given(@"^the installation time zone is Europe/Berlin and the lab opens Monday at (\d\d:\d\d)$")]
    public async Task LabOpens(string time)
    {
        Assert.Equal("Europe/Berlin", driver.Server.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<OpeningHoursOptions>>().Value.TimeZone);
        await ArrangeAsync(With(new OpeningHoursSchedule { Name = "Lab" }, DayOfWeek.Monday, $"{time}–18:30"));
    }

    private readonly List<string> _openingTimes = [];

    [When(@"^a user with German UI and a user with English UI view the opening hours of a Monday$")]
    public async Task BothView()
    {
        foreach (var culture in new[] { "de-DE", "en-US" })
        {
            var (current, ui) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            try
            {
                var week = await driver.WithAsync<OpeningHoursService, List<DayOpeningHours>>(s => s.GetWeekAsync(_id!.Value, Monday));
                _openingTimes.Add(TimeWindow.FormatMinute(week[0].Windows[0].StartMinute));
            }
            finally
            {
                (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (current, ui);
            }
        }
    }

    [Then(@"^both see (\d\d:\d\d) as opening time$")]
    public void BothSee(string time) => Assert.Equal([time, time], _openingTimes);

    [Given(@"^a schedule is open Sundays (" + Times + @")$")]
    public Task Sundays(string windows) => ArrangeAsync(With(new OpeningHoursSchedule { Name = "Lab" }, DayOfWeek.Sunday, windows));

    [When(@"^the opening hours of the Sunday on which daylight saving time starts are requested$")]
    public async Task DstSunday()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        var sunday = new DateOnly(2030, 3, 31);
        Assert.True(zone.IsInvalidTime(new DateTime(2030, 3, 31, 2, 30, 0)), "2030-03-31 is not the start of daylight saving time.");
        await RequestAsync(sunday);
    }

    [Then(@"^the result is (" + Times + @") local time$")]
    public void LocalTime(string windows) => ResultIs(windows);

    // --- Validity ---

    [Given(@"^a schedule valid from (\S+) to (\S+) with Monday (" + Times + @")$")]
    public Task ValidFromTo(string from, string to, string windows)
    {
        var schedule = With(new OpeningHoursSchedule { Name = "Lab", ValidFrom = Date(from), ValidUntil = Date(to) }, DayOfWeek.Monday, windows);
        return ArrangeAsync(schedule);
    }

    [Given(@"^the same schedule$")]
    public Task SameSchedule() => ValidFromTo("2027-03-01", "2027-07-31", "09:00–17:00");

    [When(@"^the opening hours of (?:\w+ )?(\d{4}-\d\d-\d\d) are requested$")]
    public Task OfDate(string date) => RequestAsync(Date(date));

    [Then(@"^the result is (" + Times + @"(?: and " + Times + @")*)$")]
    public void ResultIs(string windows)
    {
        var day = Assert.Single(_days);
        Assert.Equal(Windows(windows).Select(w => new TimeWindow(w.Start, w.End)), day.Windows);
    }

    [Given(@"^a schedule with only a first valid date (\S+)$")]
    public Task OnlyFirst(string from) =>
        ArrangeAsync(With(new OpeningHoursSchedule { Name = "Lab", ValidFrom = Date(from) }, DayOfWeek.Monday, "09:00–17:00"));

    [When(@"^the opening hours of any Monday after that date are requested$")]
    public Task AnyMonday() => RequestAsync(new DateOnly(2027, 3, 8), new DateOnly(2028, 6, 5), Monday);

    [Then(@"^the weekly windows apply$")]
    public void WeeklyApply() => Assert.All(_days, d => Assert.Equal([new TimeWindow(9 * 60, 17 * 60)], d.Windows));

    [When(@"^a user saves a first valid date after the last valid date$")]
    public Task Inverted() => SaveAsync(new OpeningHoursSchedule { Name = "Lab", ValidFrom = new DateOnly(2027, 8, 1), ValidUntil = new DateOnly(2027, 7, 31) });

    [Then(@"^the save is rejected with the message that the start date must not be after the end date$")]
    public void InvertedRejected() => ExpectRejected(ScheduleIssueCodes.ValidityInverted);

    // --- Exceptions ---

    [Given(@"^the lab is open Mondays (" + Times + @") and has a closed exception ""([^""]+)"" on (\S+)$")]
    public Task Holiday(string windows, string reason, string date)
    {
        var schedule = With(new OpeningHoursSchedule { Name = "Lab" }, DayOfWeek.Monday, windows);
        schedule.Exceptions.Add(Exception(reason, Date(date), Date(date)));
        return ArrangeAsync(schedule);
    }

    [Then(@"^the result is closed and the reason ""([^""]+)"" is returned$")]
    public void ClosedWithReason(string reason)
    {
        Closed();
        Assert.Equal(reason, _days.Single().ExceptionReason);
    }

    [Given(@"^the lab is open (\w+) (" + Times + @") and has an exception ""([^""]+)"" on \w+ (\S+) with (" + Times + @")$")]
    public Task Deviating(string day, string windows, string reason, string date, string exceptionWindows)
    {
        var schedule = With(new OpeningHoursSchedule { Name = "Lab" }, Day(day), windows);
        schedule.Exceptions.Add(Exception(reason, Date(date), Date(date), exceptionWindows));
        return ArrangeAsync(schedule);
    }

    [Then(@"^the result is (" + Times + @") and the reason ""([^""]+)"" is returned$")]
    public void ResultWithReason(string windows, string reason)
    {
        ResultIs(windows);
        Assert.Equal(reason, _days.Single().ExceptionReason);
    }

    private static OpeningHoursSchedule EveryDay(string name)
    {
        var schedule = new OpeningHoursSchedule { Name = name };
        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            With(schedule, day, "08:00–18:00");
        }

        return schedule;
    }

    [Given(@"^a closed exception ""([^""]+)"" from (\S+) to (\S+)$")]
    public Task ClosedRange(string reason, string from, string to)
    {
        var schedule = EveryDay("Lab");
        schedule.Exceptions.Add(Exception(reason, Date(from), Date(to)));
        return ArrangeAsync(schedule);
    }

    [When(@"^the opening hours of any date in that range are requested$")]
    public Task AnyInRange()
    {
        var exception = _schedule.Exceptions.Single();
        var days = Enumerable.Range(0, exception.EndDate.DayNumber - exception.StartDate.DayNumber + 1).Select(exception.StartDate.AddDays).ToArray();
        return RequestAsync(days);
    }

    [Given(@"^the lab is closed on Saturdays and has an exception ""([^""]+)"" on Saturday (\S+) with (" + Times + @")$")]
    public Task SaturdayException(string reason, string date, string windows)
    {
        var schedule = With(new OpeningHoursSchedule { Name = "Lab" }, DayOfWeek.Monday, "12:00–18:00");
        schedule.Exceptions.Add(Exception(reason, Date(date), Date(date), windows));
        return ArrangeAsync(schedule);
    }

    [Given(@"^a closed exception from (\S+) to (\S+)$")]
    public Task ClosedRangeUnnamed(string from, string to) => ClosedRange("Christmas break", from, to);

    [When(@"^a user saves another exception on (\S+)$")]
    public Task AnotherException(string date)
    {
        _schedule.Exceptions.Add(Exception("Staff meeting", Date(date), Date(date)));
        return SaveAsync(_schedule);
    }

    [Then(@"^the save is rejected with a message naming the conflicting exception$")]
    public void NamesConflicting() => NamesException(_schedule.Exceptions[0].Reason);

    [Then(@"^the save is rejected with a message naming ""([^""]+)""$")]
    public void NamesException(string reason)
    {
        var result = _results.Last();
        Assert.Contains(result.Errors, e => e.Code == ScheduleIssueCodes.ExceptionsOverlap && e.Args.Contains(reason));
    }

    [Given(@"^a schedule valid until (\S+) with an open exception on (\S+)$")]
    public Task ValidUntilWithException(string until, string date)
    {
        var schedule = EveryDay("Lab");
        schedule.ValidUntil = Date(until);
        schedule.Exceptions.Add(Exception("Open day", Date(date), Date(date), "10:00–18:00"));
        return ArrangeAsync(schedule);
    }

    // --- Parents ---

    [Given(@"^""Building"" is open Monday (" + Times + @"(?: and " + Times + @")?) and ""Lab"" \(parent ""Building""\) has Monday (" + Times + @")$")]
    public async Task BuildingAndLab(string building, string lab)
    {
        await ArrangeAsync(With(new OpeningHoursSchedule { Name = "Building" }, DayOfWeek.Monday, building));
        await ArrangeAsync(With(new OpeningHoursSchedule { Name = "Lab" }, DayOfWeek.Monday, lab), "Building");
    }

    [When(@"^the effective opening hours of ""(\w+)"" on a Monday are requested$")]
    public Task EffectiveMonday(string name) => RequestAsync(driver.Schedule(name), Monday);

    [Given(@"^""Building"" has a closed exception ""([^""]+)"" and ""Lab"" has parent ""Building"" and no exception$")]
    public async Task BuildingHoliday(string reason)
    {
        var building = EveryDay("Building");
        building.Exceptions.Add(Exception(reason, new DateOnly(2030, 12, 23), new DateOnly(2031, 1, 6)));
        await ArrangeAsync(building);
        await ArrangeAsync(EveryDay("Lab"), "Building");
    }

    [When(@"^the effective opening hours of ""(\w+)"" on a date in the break are requested$")]
    public Task EffectiveInBreak(string name) => RequestAsync(driver.Schedule(name), new DateOnly(2030, 12, 27));

    [Given(@"^""Building"" is open Monday (" + Times + @")$")]
    public Task BuildingOpen(string windows) => ArrangeAsync(With(new OpeningHoursSchedule { Name = "Building" }, DayOfWeek.Monday, windows));

    [When(@"^a user saves ""Lab"" with parent ""Building"" and Monday (" + Times + @")$")]
    public Task SavesLabWithParent(string windows)
    {
        var lab = With(new OpeningHoursSchedule { Name = "Lab", ParentScheduleId = driver.Schedule("Building") }, DayOfWeek.Monday, windows);
        return SaveAsync(lab);
    }

    [Then(@"^the save succeeds and the user is shown a hint that Monday (" + Times + @") lies outside the parent's weekly hours$")]
    public void Hint(string window)
    {
        var result = _results.Single();
        Assert.True(result.Succeeded);
        var hint = Assert.Single(result.Hints);
        Assert.Equal(ScheduleIssueCodes.WindowOutsideParent, hint.Code);
        Assert.Equal($"Monday | {window} | Building", Args(hint));
    }

    [When(@"^a user sets the parent of ""(\w+)"" to ""(\w+)""$")]
    public async Task SetsParent(string name, string parent)
    {
        if (!_schedulesArranged.Contains(name) && name == parent)
        {
            await ArrangeAsync(new OpeningHoursSchedule { Name = name });
        }

        var schedule = await LoadAsync(name);
        schedule.ParentScheduleId = driver.Schedule(parent);
        await SaveAsync(schedule);
    }

    private readonly HashSet<string> _schedulesArranged = [];

    [Then(@"^the save is rejected with the message that a schedule cannot be limited by itself$")]
    public void SelfParent() => ExpectRejected(ScheduleIssueCodes.ParentSelf);

    [Given(@"^""Lab"" has parent ""Building""$")]
    public async Task LabHasParent()
    {
        await ArrangeAsync(new OpeningHoursSchedule { Name = "Building" });
        await ArrangeAsync(new OpeningHoursSchedule { Name = "Lab" }, "Building");
        _schedulesArranged.UnionWith(["Building", "Lab"]);
    }

    [Then(@"^the save is rejected with the message that the parent would create a cycle$")]
    public void Cycle() => ExpectRejected(ScheduleIssueCodes.ParentCycle);

    // --- Effective hours and intervals ---

    [Given(@"^a schedule with Monday (" + Times + @") and (" + Times + @")$")]
    public Task Adjacent(string first, string second) =>
        ArrangeAsync(With(new OpeningHoursSchedule { Name = "Lab" }, DayOfWeek.Monday, $"{first} {second}"));

    [When(@"^the effective opening hours of a Monday are requested$")]
    public Task EffectiveOfMonday() => RequestAsync(Monday);

    [Then(@"^the result is the single window (" + Times + @")$")]
    public void SingleWindow(string window) => ResultIs(window);

    [Given(@"^""Lab"" is effectively open Monday (" + Times + @"(?: and " + Times + @")?)$")]
    public Task EffectivelyOpen(string windows) => ArrangeAsync(With(new OpeningHoursSchedule { Name = "Lab" }, DayOfWeek.Monday, windows));

    private async Task CheckAsync(DateTime start, DateTime end) =>
        _inside = await driver.WithAsync<OpeningHoursService, bool>(s => s.IsWithinOpeningHoursAsync(_id!.Value, start, end));

    [When(@"^the interval Monday (\d\d:\d\d)–(\d\d:\d\d) is checked$")]
    public Task IntervalChecked(string start, string end) => CheckAsync(service.At(start), service.At(end));

    [Then(@"^the result is ""(inside|outside) opening hours""$")]
    public void Inside(string result) => Assert.Equal(result == "inside", _inside);

    [Given(@"^a schedule open Friday (" + Times + @") and Saturday (" + Times + @")$")]
    public async Task FridaySaturday(string friday, string saturday)
    {
        var schedule = With(new OpeningHoursSchedule { Name = "Lab" }, DayOfWeek.Friday, friday);
        await ArrangeAsync(With(schedule, DayOfWeek.Saturday, saturday));
    }

    [When(@"^the interval Friday (\d\d:\d\d) to Saturday (\d\d:\d\d) is checked$")]
    public Task FridayToSaturday(string start, string end) => CheckAsync(service.At(start, 4), service.At(end, 5));

    // --- Delete ---

    private async Task DeleteAsync(string name) =>
        _results.Add(await driver.WithAsync<OpeningHoursService, OpeningHoursResult>(async s => await s.DeleteAsync(await driver.AdministratorAsync(), driver.Schedule(name))));

    [Given(@"^""Lab"" is not the parent of any schedule and no resource uses it$")]
    public Task Unused()
    {
        var schedule = With(new OpeningHoursSchedule { Name = "Lab" }, DayOfWeek.Monday, "12:00–18:00");
        schedule.Exceptions.Add(Exception("Holiday", new DateOnly(2030, 5, 1), new DateOnly(2030, 5, 1)));
        return ArrangeAsync(schedule);
    }

    [When(@"^an authorized user deletes ""(\w+)"" and confirms$")]
    public Task DeletesConfirmed(string name) => DeleteAsync(name);

    [Then(@"^""(\w+)"" with its windows and exceptions no longer exists$")]
    public async Task Gone(string name)
    {
        Assert.True(_results.Single().Succeeded);
        await using var db = await driver.DbAsync();
        var id = driver.Schedule(name);
        Assert.False(await db.OpeningHoursSchedules.AnyAsync(s => s.Id == id));
        Assert.False(await db.Set<WeeklyTimeWindow>().AnyAsync(w => w.ScheduleId == id));
        Assert.False(await db.Set<OpeningHoursException>().AnyAsync(e => e.ScheduleId == id));
    }

    [When(@"^a user deletes ""(\w+)""$")]
    public Task Deletes(string name) => DeleteAsync(name);

    [Then(@"^the deletion is rejected with the message that ""(\w+)"" limits ""(\w+)""$")]
    public void Limits(string parent, string child)
    {
        var issue = Assert.Single(_results.Single().Errors);
        Assert.Equal((DeleteIssueCodes.ScheduleInUse, $"{parent} | {child}"), (issue.Code, Args(issue)));
    }

    /// <summary>The resource overrides the opening hours of its group, which uses other opening hours, so only the resource uses "Lab".</summary>
    [Given(@"^""([^""]+)"" uses ""Lab"" as default schedule$")]
    public async Task ResourceUses(string resource)
    {
        var lab = await driver.ScheduleAsync();
        var group = await driver.NewGroupAsync("Laser cutting");
        group.DefaultScheduleId = await driver.CreateScheduleAsync(new OpeningHoursSchedule { Name = "Workshop" });
        var result = await driver.WithAsync<ResourceGroupService, ResourceResult>(async s => await s.SaveAsync(await driver.AdministratorAsync(), group));
        Assert.True(result.Succeeded);
        await driver.CreateResourceInGroupAsync(resource, result.Id!.Value, r => r.DefaultScheduleId = lab);
        _id = lab;
    }

    [Given(@"^group ""([^""]+)"" uses ""Lab"" as default schedule$")]
    public async Task GroupUses(string group)
    {
        await driver.GroupAsync(group);
        _id = driver.Schedule("Lab");
    }

    [Then(@"^the deletion is rejected with the message that ""([^""]+)"" uses ""(\w+)""$")]
    public void Uses(string resource, string schedule)
    {
        var issue = Assert.Single(_results.Single().Errors);
        Assert.Equal((DeleteIssueCodes.ScheduleUsedByResource, $"{schedule} | {resource}"), (issue.Code, Args(issue)));
    }

    // --- Exceptions on the same date ---

    [Given(@"^exceptions ""([^""]+)"" on (\S+) with (" + Times + @") and ""([^""]+)"" on (\S+) with (" + Times + @")$")]
    public void TwoExceptions(string first, string firstDate, string firstWindows, string second, string secondDate, string secondWindows)
    {
        _schedule = EveryDay("Lab");
        _schedule.Exceptions.Add(Exception(first, Date(firstDate), Date(firstDate), firstWindows));
        _schedule.Exceptions.Add(Exception(second, Date(secondDate), Date(secondDate), secondWindows));
    }

    [When(@"^the schedule is saved and the opening hours of (\S+) are requested$")]
    public async Task SavedAndRequested(string date)
    {
        await SaveAsync(_schedule);
        await RequestAsync(Date(date));
    }

    [Then(@"^the save succeeds and the result is (" + Times + @") and (" + Times + @") with the reasons ""([^""]+)""$")]
    public void TwoWindowsWithReasons(string first, string second, string reasons)
    {
        Assert.True(_results.Single().Succeeded, string.Join(", ", _results.Single().Errors.Select(e => e.Code)));
        ResultIs($"{first} {second}");
        Assert.Equal(reasons, _days.Single().ExceptionReason);
    }

    [Given(@"^an exception ""([^""]+)"" on (\S+) with (" + Times + @")$")]
    public Task OneException(string reason, string date, string windows)
    {
        var schedule = EveryDay("Lab");
        schedule.Exceptions.Add(Exception(reason, Date(date), Date(date), windows));
        return ArrangeAsync(schedule);
    }

    [When(@"^a user saves another exception ""([^""]+)"" on (\S+) with (" + Times + @")$")]
    public Task AnotherOpenException(string reason, string date, string windows)
    {
        _schedule.Exceptions.Add(Exception(reason, Date(date), Date(date), windows));
        return SaveAsync(_schedule);
    }

    [Given(@"^an exception ""([^""]+)"" from (\S+) to (\S+) with (" + Times + @") and an exception ""([^""]+)"" on (\S+) with (" + Times + @")$")]
    public Task RangeAndDay(string first, string from, string to, string firstWindows, string second, string date, string secondWindows)
    {
        var schedule = EveryDay("Lab");
        schedule.Exceptions.Add(Exception(first, Date(from), Date(to), firstWindows));
        schedule.Exceptions.Add(Exception(second, Date(date), Date(date), secondWindows));
        return ArrangeAsync(schedule);
    }

    // --- Colour ---

    [When(@"^an authorized user saves ""(\w+)"" with colour (\w+)$")]
    public Task SavesColour(string name, string colour) =>
        SaveAsync(new OpeningHoursSchedule { Name = name, Color = Enum.Parse<ScheduleColor>(colour, ignoreCase: true) });

    [When(@"^an authorized user saves ""(\w+)"" without a colour$")]
    public Task SavesWithoutColour(string name) => SaveAsync(new OpeningHoursSchedule { Name = name });

    private async Task<ScheduleColor?> ColourAsync(string name)
    {
        Assert.True(_results.Single().Succeeded);
        await using var db = await driver.DbAsync();
        return await db.OpeningHoursSchedules.Where(s => s.Name == name).Select(s => s.Color).SingleAsync();
    }

    [Then(@"^""(\w+)"" has colour (\w+)$")]
    public async Task HasColour(string name, string colour) => Assert.Equal(Enum.Parse<ScheduleColor>(colour, ignoreCase: true), await ColourAsync(name));

    [Then(@"^""(\w+)"" has no colour$")]
    public async Task NoColour(string name) => Assert.Null(await ColourAsync(name));
}
