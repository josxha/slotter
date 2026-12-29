using Microsoft.EntityFrameworkCore;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.OpeningHours;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Resource rules through <see cref="ResourceService"/> and <see cref="BookingRules"/>. "Monday" is today; "Friday" the Friday after,
/// "Tuesday" and later Mondays follow it.
/// </summary>
[Binding]
[Scope(Feature = "resources")]
public sealed class ResourcesSteps(SlotterDriver driver, ServiceSteps service, ScenarioContext scenario)
{
    private string? _resource;
    private ResourceResult? _save;
    private List<BookingIssue>? _issues;
    private decimal? _price;
    private readonly Dictionary<string, ResourceOptionValue> _values = [];
    private List<string>? _schedules;
    private int? _blockedTime;

    // --- Helpers ---

    private async Task<ResourceResult> SaveAsync(Resource resource) =>
        _save = await driver.WithAsync<ResourceService, ResourceResult>(async s => await s.SaveAsync(await driver.AdministratorAsync(), resource));

    /// <summary>
    /// A valid new resource in group <see cref="SlotterDriver.DefaultGroup"/> that sets 1 instance, 30-minute slots, default schedule
    /// "Lab" and access for all itself.
    /// </summary>
    private async Task<Resource> NewAsync(string name = "Laser cutter") => new()
    {
        Name = name,
        GroupId = await driver.GroupAsync(),
        Instances = 1,
        SlotMinutes = 30,
        DefaultScheduleId = await driver.ScheduleAsync(),
        BookableByAll = true,
    };

    private async Task SaveNewAsync(Action<Resource> change)
    {
        var resource = await NewAsync();
        change(resource);
        await SaveAsync(resource);
    }

    /// <summary>The save failed with <paramref name="code"/> (null: any code) at <paramref name="field"/> (null: any field).</summary>
    private void ExpectRejected(string? code, string? field = null)
    {
        Assert.NotNull(_save);
        Assert.False(_save.Succeeded, "The resource was saved.");
        Assert.Contains(_save.Errors, e => (code is null || e.Code == code) && (field is null || e.Field == field));
    }

    private async Task<Resource> LoadAsync(string name)
    {
        await using var db = await driver.DbAsync();
        return await db.Resources.AsNoTracking().Include(r => r.Options).SingleAsync(r => r.Name == name);
    }

    private async Task<string> UserAsync(string userName, params string[] permissions)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, permissions, act: false);
        }

        return driver.User(userName).Id;
    }

    private async Task<string> RoleAsync(string name, params string[] permissions) =>
        driver.HasRole(name) ? driver.RoleId(name) : await driver.CreateRoleAsync(name, permissions);

    private async Task CheckAsync(string booker, string target, DateTime start, DateTime end, IReadOnlyCollection<int>? values = null) =>
        _issues = await driver.WithAsync<ResourceService, List<BookingIssue>?>(s =>
            s.CheckBookingAsync(driver.User(booker).Id, driver.User(target).Id, driver.Resource(_resource!), start, end, values ?? []));

    /// <summary>A bookable interval of the default resource: Monday 13:00–14:00 inside "Lab".</summary>
    private Task CheckAsync(string booker, string target, IReadOnlyCollection<int>? values = null) =>
        CheckAsync(booker, target, service.At("13:00"), service.At("14:00"), values);

    private static OpeningHoursSchedule Hours(string name, IEnumerable<DayOfWeek> days, string start, string end)
    {
        var schedule = new OpeningHoursSchedule { Name = name };
        foreach (var day in days)
        {
            schedule.WeeklyWindows.Add(new WeeklyTimeWindow
            {
                DayOfWeek = day,
                StartMinute = (int)TimeSpan.Parse(start).TotalMinutes,
                EndMinute = end == "24:00" ? TimeWindow.MinutesPerDay : (int)TimeSpan.Parse(end).TotalMinutes,
            });
        }

        return schedule;
    }

    private async Task<int> ScheduleAsync(string name, string start, string end, params DayOfWeek[] days)
    {
        try
        {
            return driver.Schedule(name);
        }
        catch (InvalidOperationException)
        {
            return await driver.CreateScheduleAsync(Hours(name, days, start, end));
        }
    }

    private async Task ResourceAsync(string name, Action<Resource>? configure = null, IReadOnlyCollection<string>? accessRoles = null)
    {
        await driver.CreateResourceAsync(name, accessRoles: accessRoles, configure: configure);
        _resource = name;
    }

    // --- Resource data ---

    [When(@"^an authorized user saves ""([^""]+)"" with price (\d+\.\d\d), slot length (\d+) minutes and default schedule ""Lab""$")]
    public async Task SavesResource(string name, decimal price, int slot)
    {
        var resource = await NewAsync(name);
        (resource.Price, resource.SlotMinutes) = (price, slot);
        await SaveAsync(resource);
        _resource = name;
    }

    [When(@"^an authorized user saves ""([^""]+)"" with price (\d+\.\d\d)( per (?:hour|day|week)| and no price unit)$")]
    public async Task SavesResourceWithPrice(string name, decimal price, string unit)
    {
        var resource = await NewAsync(name);
        resource.Price = price;
        if (unit != " and no price unit")
        {
            resource.PriceUnit = Patterns.PriceUnit(unit);
        }

        await SaveAsync(resource);
        _resource = name;
    }

    [Then(@"^the resource ""([^""]+)"" has the price (\d+\.\d\d) per (hour|day|week)$")]
    public async Task HasPrice(string name, decimal price, string unit)
    {
        Assert.True(_save!.Succeeded, string.Join(", ", _save.Errors.Select(e => e.Code)));
        var resource = await LoadAsync(name);
        Assert.Equal((price, Patterns.PriceUnit(unit)), (resource.Price, resource.PriceUnit));
    }

    [Then(@"^the resource ""([^""]+)"" exists with these values$")]
    public async Task ExistsWithValues(string name)
    {
        Assert.True(_save!.Succeeded, string.Join(", ", _save.Errors.Select(e => e.Code)));
        var resource = await LoadAsync(name);
        Assert.Equal((5.00m, 1, 30, await driver.ScheduleAsync()), (resource.Price, resource.Instances, resource.SlotMinutes, resource.DefaultScheduleId));
    }

    [Given(@"^a resource ""([^""]+)""$")]
    public Task AResource(string name) => ResourceAsync(name);

    [When(@"^a resource ""([^""]+)"" is saved$")]
    public Task ResourceSaved(string name) => SaveNewAsync(r => r.Name = name);

    [Then(@"^the save is rejected with the message that the name is already used$")]
    public void NameUsed() => ExpectRejected(ResourceIssueCodes.NameDuplicate, ResourceFields.Name);

    [When(@"^a resource is saved with price per hour (-?\d+)$")]
    public Task SavedWithPrice(decimal price) => SaveNewAsync(r => r.Price = price);

    [Then(@"^the save is rejected with a message at the (price|minimum duration|schedule|access setting|deadline|buffer after|options|booking horizon)$")]
    public void RejectedAt(string field) => ExpectRejected(
        field switch
        {
            // Conflicting booking rules of options, or options on a member.
            "options" => null,
            "price" => ResourceIssueCodes.PriceInvalid,
            "minimum duration" => ResourceIssueCodes.MinDurationInvalid,
            "schedule" => ResourceIssueCodes.ScheduleRequired,
            "access setting" => ResourceIssueCodes.AccessRoleRequired,
            "buffer after" => ResourceIssueCodes.BufferInvalid,
            "booking horizon" => ResourceIssueCodes.BookingHorizonInvalid,
            _ => ResourceIssueCodes.CancellationDeadlineInvalid,
        },
        field switch
        {
            "options" => ResourceFields.Options,
            "price" => ResourceFields.Price,
            "minimum duration" => ResourceFields.MinDuration,
            "schedule" => ResourceFields.Schedule,
            "access setting" => ResourceFields.Access,
            "buffer after" => ResourceFields.BufferAfter,
            "booking horizon" => ResourceFields.BookingHorizon,
            _ => ResourceFields.CancellationDeadline,
        });

    [When(@"^a resource is saved with slot length (\d+) minutes$")]
    public Task SavedWithSlot(int minutes) => SaveNewAsync(r => r.SlotMinutes = minutes);

    [Then(@"^the save is rejected because (\d+) does not divide 1440$")]
    public void SlotRejected(int minutes)
    {
        Assert.NotEqual(0, 1440 % minutes);
        ExpectRejected(ResourceIssueCodes.SlotLengthInvalid, ResourceFields.SlotMinutes);
    }

    [Then(@"^the save succeeds$")]
    public void SaveSucceeds() => Assert.True(_save!.Succeeded, string.Join(", ", _save.Errors.Select(e => e.Code)));

    [Given(@"^""([^""]+)"" with slot length (\d+) minutes and ""Lab"" open every day 00:00–24:00$")]
    public async Task OpenAllDay(string resource, int slot)
    {
        var lab = await driver.CreateScheduleAsync(Hours("Lab", Enum.GetValues<DayOfWeek>(), "00:00", "24:00"));
        await ResourceAsync(resource, r => (r.SlotMinutes, r.DefaultScheduleId) = (slot, lab));
        await UserAsync("anna", Permissions.BookResources);
    }

    [When(@"^a resource with slot length (\d+) minutes is saved with minimum duration (\d+) minutes$")]
    public Task SavedWithMinimum(int slot, int minimum) => SaveNewAsync(r => (r.SlotMinutes, r.MinDurationMinutes) = (slot, minimum));

    [When(@"^a resource with slot length (\d+) is saved with buffer after (\d+)$")]
    public Task SavedWithBuffer(int slot, int buffer) => SaveNewAsync(r => (r.SlotMinutes, r.BufferAfterMinutes) = (slot, buffer));

    [When(@"^a resource that overrides the opening hours is saved without a default schedule$")]
    public Task SavedWithoutSchedule() => SaveNewAsync(r => r.DefaultScheduleId = 0);

    // --- Role schedules ---

    [Given(@"^""([^""]+)"" with default schedule ""Lab"" and role schedule ""(\w+)"" → ""(\w+)""$")]
    public async Task RoleSchedule(string resource, string role, string schedule)
    {
        var roleId = await RoleAsync(role, Permissions.BookResources);
        var scheduleId = await ScheduleAsync(schedule, "07:00", "22:00", DayOfWeek.Monday);
        await ResourceAsync(resource, r => r.OwnRoleSchedules = [new ResourceRoleSchedule { RoleId = roleId, ScheduleId = scheduleId }]);
    }

    [When(@"^the applicable schedules for a holder of ""(\w+)"" are determined$")]
    public async Task ApplicableForHolder(string role)
    {
        await UserAsync("anna", Permissions.BookResources);
        await driver.AddToRoleAsync("anna", role);
        await ApplicableAsync("anna");
    }

    [When(@"^the applicable schedules for a user without ""(\w+)"" are determined$")]
    public Task ApplicableForOther(string role) => ApplicableAsync("max");

    private async Task ApplicableAsync(string userName)
    {
        var userId = await UserAsync(userName, Permissions.BookResources);

        var resource = await driver.WithAsync<ResourceService, Resource?>(s => s.GetAsync(driver.Resource(_resource!)));
        var party = await driver.WithAsync<ResourceService, BookingParty>(s => s.GetPartyAsync(userId));
        var ids = BookingRules.ApplicableScheduleIds(resource!, party);
        await using var db = await driver.DbAsync();
        var names = await db.OpeningHoursSchedules.Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name);
        _schedules = ids.Select(id => names[id]).ToList();
    }

    [Then(@"^they are ""(\w+)"" and ""(\w+)""$")]
    public void TheyAre(string first, string second) => Assert.Equal([first, second], _schedules!);

    [Then(@"^it is only ""(\w+)""$")]
    public void OnlyOne(string name) => Assert.Equal([name], _schedules!);

    [When(@"^a resource is saved with two role schedules for ""(\w+)""$")]
    public async Task TwoRoleSchedules(string role)
    {
        var roleId = await RoleAsync(role);
        var lab = await driver.ScheduleAsync();
        var building = await ScheduleAsync("Building", "07:00", "22:00", DayOfWeek.Monday);
        await SaveNewAsync(r => r.OwnRoleSchedules =
        [
            new ResourceRoleSchedule { RoleId = roleId, ScheduleId = lab },
            new ResourceRoleSchedule { RoleId = roleId, ScheduleId = building },
        ]);
    }

    [Then(@"^the save is rejected with the message that the role is used twice$")]
    public void RoleTwice() => ExpectRejected(ResourceIssueCodes.RoleScheduleDuplicate);

    // --- Booking access ---

    [Given(@"^""([^""]+)"" is bookable by all$")]
    public Task BookableByAll(string resource) => ResourceAsync(resource);

    [When(@"^access is checked for any signed-in user$")]
    public async Task CheckAnyUser()
    {
        await UserAsync("anna", Permissions.BookResources);
        await CheckAsync("anna", "anna");
    }

    [Then(@"^the user may book it$")]
    public void MayBook() => Assert.Empty(_issues!);

    [Given(@"^""([^""]+)"" is restricted to role ""(\w+)""$")]
    public async Task Restricted(string resource, string role)
    {
        await RoleAsync(role);
        await ResourceAsync(resource, accessRoles: [role]);
        if (scenario.ScenarioInfo.Title == "Role granted")
        {
            // "the same resource": "jdoe" was checked without the role before.
            await UserAsync("jdoe", Permissions.BookResources);
            await CheckAsync("jdoe", "jdoe");
            Assert.Contains(_issues!, i => i.Violation == BookingViolation.NoAccess);
        }
    }

    [When(@"^access is checked for a user without ""(\w+)""$")]
    public async Task CheckWithout(string role)
    {
        await UserAsync("max", Permissions.BookResources);
        await CheckAsync("max", "max");
    }

    [Then(@"^the result is ""([^""]+)""$")]
    public void ResultIs(string text) => Assert.Contains(ServiceSteps.Issue(text), _issues!);

    [Given(@"^the same resource$")]
    public async Task SameResource()
    {
        switch (scenario.ScenarioInfo.Title)
        {
            case "Role schedule does not apply to others":
                await RoleSchedule("Laser cutter", "Staff", "Building");
                break;
            case "Role granted":
                await Restricted("Laser cutter", "Laser");
                break;
            case "Several violations":
                await AllRulesArranged();
                break;
            case "No hourly price left after replacing":
                await WithPrice("Sewing machine", 0.50m, " per hour", @" and ""Lending"" 5.00 per day (replaces)");
                break;
            case "Day slots start at midnight":
                await OpenAllDay("Sewing machine", 1440);
                break;
            case "Lending of 30 hours":
                await SewingAsync();
                break;
            default:
                throw new PendingStepException($"\"the same resource\" is not arranged for \"{scenario.ScenarioInfo.Title}\".");
        }
    }

    [When(@"^""(\w+)"" is added to role ""(\w+)"" and access is checked again$")]
    public async Task AddedAndChecked(string userName, string role)
    {
        await driver.AddToRoleAsync(userName, role);
        await CheckAsync(userName, userName);
    }

    [Then(@"^""(\w+)"" may book it without signing in again$")]
    public void MayBookWithoutSignIn(string userName) => Assert.Empty(_issues!);

    [When(@"^a resource restricted to roles is saved without a role$")]
    public Task RestrictedWithoutRole() => SaveNewAsync(r => (r.BookableByAll, r.OwnAccessRoles) = (false, []));

    // --- Booking for others ---

    private async Task LaserRoleAsync(string? member = null)
    {
        await RoleAsync("Laser");
        await ResourceAsync("Laser cutter", accessRoles: ["Laser"]);
        if (member is not null)
        {
            await UserAsync(member);
            await driver.AddToRoleAsync(member, "Laser");
        }
    }

    [Given(@"^""Laser cutter"" restricted to ""Laser""; role ""Student assistant"" holds the permission ""Book for others""; ""assistant"" holds ""Student assistant"", ""jdoe"" holds ""Laser""$")]
    public async Task AssistantArranged()
    {
        await LaserRoleAsync("jdoe");
        await driver.CreateRoleAsync("Student assistant", [Permissions.BookForOthers]);
        await UserAsync("assistant");
        await driver.AddToRoleAsync("assistant", "Student assistant");
    }

    [When(@"^""(\w+)"" checks a booking for ""(\w+)""$")]
    public async Task ChecksFor(string booker, string target)
    {
        await UserAsync(booker);
        await UserAsync(target);
        await CheckAsync(booker, target);
    }

    [Then(@"^no access violation is reported$")]
    public void NoAccessViolation()
    {
        Assert.NotNull(_issues);
        Assert.DoesNotContain(_issues, i => i.Violation is BookingViolation.NoAccess or BookingViolation.NotAllowedForOthers
            or BookingViolation.SelfBookingNotAllowed or BookingViolation.OptionValueNoPermission);
    }

    [Given(@"^the same resource and ""(\w+)"" without ""Laser""; ""assistant"" does not hold ""Book without access""$")]
    public async Task SameAndWithout(string userName)
    {
        await AssistantArranged();
        await UserAsync(userName);
    }

    [Then(@"^""([^""]+)"" is reported for ""(\w+)""$")]
    public void ReportedFor(string text, string userName) => Assert.Contains(ServiceSteps.Issue(text), _issues!);

    [Given(@"^""(\w+)"" holds ""Laser"" and no role with ""Book for others""$")]
    public async Task HoldsLaserOnly(string userName)
    {
        await LaserRoleAsync(userName);
        await UserAsync("max");
    }

    [Then(@"^""([^""]+)"" is reported$")]
    public void Reported(string text)
    {
        var expected = ServiceSteps.Issue(text);
        Assert.Contains(_issues!, i => i.Violation == expected.Violation && (expected.Subject is null || i.Subject == expected.Subject));
    }

    // --- End rules ---

    private async Task EndRuleAsync(string resource, EndRule rule, string start, string end, params DayOfWeek[] days)
    {
        var lab = await driver.CreateScheduleAsync(Hours("Lab", days, start, end));
        await ResourceAsync(resource, r => (r.EndRule, r.DefaultScheduleId) = (rule, lab));
        await UserAsync("anna", Permissions.BookResources);
    }

    [Given(@"^""([^""]+)"" with rule ""end may exceed opening hours"" and schedule ""Lab"" open Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public Task EndMayExceed(string resource, string start, string end) =>
        EndRuleAsync(resource, EndRule.EndMayExceed, start, end, DayOfWeek.Monday);

    [Given(@"^""([^""]+)"" with rule ""end in a later opening window"" and ""Lab"" open Friday and Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public Task EndInLater(string resource, string start, string end) =>
        EndRuleAsync(resource, EndRule.EndInLaterOpening, start, end, DayOfWeek.Friday, DayOfWeek.Monday);

    [Given(@"^the same ""Camera""$")]
    public Task SameCamera() => EndInLater("Camera", "12:00", "20:00");

    [Given(@"^""([^""]+)"" with rule ""within opening hours"" and ""Lab"" open Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public Task WithinOpening(string resource, string start, string end) =>
        EndRuleAsync(resource, EndRule.WithinOpeningHours, start, end, DayOfWeek.Monday);

    /// <summary>A day the specs name: Monday is today; an interval that starts on Friday uses the Friday after and the Monday after it.</summary>
    private DateTime Moment(string day, string time, string? startDay = null)
    {
        var offset = ServiceSteps.Offset(day);
        if (startDay is not null && offset < ServiceSteps.Offset(startDay))
        {
            offset += 7;
        }

        return service.At(time, offset);
    }

    [When(@"^the interval (\w+) (\d\d:\d\d) to (\w+) (\d\d:\d\d) is checked$")]
    public Task IntervalChecked(string startDay, string start, string endDay, string end) =>
        CheckAsync("anna", "anna", Moment(startDay, start), Moment(endDay, end, startDay));

    [When(@"^the interval Monday (\d\d:\d\d)–(\d\d:\d\d) is checked$")]
    public Task MondayChecked(string start, string end) => CheckAsync("anna", "anna", service.At(start), service.At(end));

    [Then(@"^the interval fits the opening hours$")]
    public void Fits() => Assert.DoesNotContain(_issues!, i => i.Violation == BookingViolation.OutsideOpeningHours);

    [Given(@"^""([^""]+)"" with default ""Lab"" \(Monday (\d\d:\d\d)–(\d\d:\d\d)\) and role schedule ""(\w+)"" → ""(\w+)"" \(Monday (\d\d:\d\d)–(\d\d:\d\d)\)$")]
    public async Task DefaultAndRole(string resource, string labStart, string labEnd, string role, string schedule, string start, string end)
    {
        var lab = await driver.CreateScheduleAsync(Hours("Lab", [DayOfWeek.Monday], labStart, labEnd));
        var other = await driver.CreateScheduleAsync(Hours(schedule, [DayOfWeek.Monday], start, end));
        var roleId = await RoleAsync(role, Permissions.BookResources);
        await ResourceAsync(resource, r => (r.DefaultScheduleId, r.OwnRoleSchedules) = (lab, [new ResourceRoleSchedule { RoleId = roleId, ScheduleId = other }]));
    }

    [When(@"^a holder of ""(\w+)"" checks Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task HolderChecks(string role, string start, string end)
    {
        await UserAsync("anna");
        await driver.AddToRoleAsync("anna", role);
        await CheckAsync("anna", "anna", service.At(start), service.At(end));
    }

    // --- Options with booking rules ---

    private readonly List<string> _ruleOptions = [];
    private ResourceResult? _optionResult;

    /// <summary>
    /// "Sewing machine" (slot 1 hour, within opening hours, "Lab" Monday to Friday 12:00–18:00) with "Booking type": "On site" without rules,
    /// "Lending" with slot length 1 day and end rule "end in a later opening window".
    /// </summary>
    private async Task SewingAsync()
    {
        var lab = await ScheduleAsync("Lab", "12:00", "18:00", DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
            DayOfWeek.Friday);
        var option = await driver.OptionAsync("Booking type",
            new ResourceOptionValue { Name = "On site" },
            new ResourceOptionValue { Name = "Lending", SlotMinutes = 1440, EndRule = EndRule.EndInLaterOpening });
        await ResourceAsync("Sewing machine", r => (r.SlotMinutes, r.EndRule, r.DefaultScheduleId, r.Options) =
            (60, EndRule.WithinOpeningHours, lab, [new ResourceOptionAssignment { OptionId = option, Required = true }]));
        await UserAsync("anna", Permissions.BookResources);
    }

    private async Task<int> ValueIdAsync(string option, string value)
    {
        await using var db = await driver.DbAsync();
        return await db.ResourceOptionValues.Where(v => v.Name == value && db.ResourceOptions.Any(o => o.Id == v.OptionId && o.Name == option))
            .Select(v => v.Id).SingleAsync();
    }

    [Given(@"^options ""([^""]+)"" and ""([^""]+)"" each contain a value with slot length 1 day$")]
    public async Task OptionsWithRules(string first, string second)
    {
        await driver.OptionAsync(first, new ResourceOptionValue { Name = "Lending", SlotMinutes = 1440 });
        await driver.OptionAsync(second, new ResourceOptionValue { Name = "Week", SlotMinutes = 1440 });
        _ruleOptions.AddRange([first, second]);
    }

    [When(@"^a resource is saved with both$")]
    public async Task SavedWithBoth()
    {
        var ids = new List<int>();
        foreach (var name in _ruleOptions)
        {
            ids.Add(await driver.OptionAsync(name));
        }

        await SaveNewAsync(r => r.Options = ids.Select(id => new ResourceOptionAssignment { OptionId = id }).ToList());
    }

    [Given(@"^""([^""]+)"" with slot length 1 hour uses ""([^""]+)""$")]
    public async Task HourlyUses(string resource, string option)
    {
        var id = await driver.OptionAsync(option, new ResourceOptionValue { Name = "Lending", SlotMinutes = 1440 });
        await ResourceAsync(resource, r => (r.SlotMinutes, r.Options) = (60, [new ResourceOptionAssignment { OptionId = id }]));
    }

    [When(@"^the value ""([^""]+)"" of ""([^""]+)"" is saved with slot length (\d+) minutes$")]
    public async Task ValueSavedWithSlot(string value, string option, int minutes)
    {
        var id = await driver.OptionAsync(option);
        _optionResult = await driver.WithAsync<ResourceOptionService, ResourceResult>(async s =>
        {
            var loaded = (await s.GetAsync(id))!;
            loaded.Values.Single(v => v.Name == value).SlotMinutes = minutes;
            return await s.SaveAsync(await driver.AdministratorAsync(), loaded);
        });
    }

    [Then(@"^the save is rejected with the message that ""([^""]+)"" uses the option$")]
    public void RejectedUsesOption(string resource)
    {
        Assert.NotNull(_optionResult);
        Assert.Contains(_optionResult.Errors, e => e.Code == ResourceIssueCodes.OptionSlotNotMultiple && (string)e.Args[0] == resource);
    }

    [Given(@"^""Sewing machine"" with slot length 1 hour, end rule ""within opening hours"" and ""Lab"" open Monday to Friday 12:00–18:00; ""Lending"" of ""Booking type"" with slot length 1 day and end rule ""end in a later opening window""$")]
    public Task Sewing() => SewingAsync();

    [Given(@"^the same resource and the value ""On site"" without booking rules$")]
    public Task SameSewing() => SewingAsync();

    [When(@"^the interval (\w+) (\d\d:\d\d) to (\w+) (\d\d:\d\d) with ""([^""]+)"" is checked$")]
    public async Task IntervalWithValueChecked(string startDay, string start, string endDay, string end, string value) =>
        await CheckAsync("anna", "anna", Moment(startDay, start), Moment(endDay, end, startDay), [await ValueIdAsync("Booking type", value)]);

    // --- Price ---

    [Given(@"^""([^""]+)"" with price (\d+\.\d\d)((?: per (?:hour|day|week))?)(.*)$")]
    public async Task WithPrice(string resource, decimal price, string unit, string values)
    {
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(values,
                     @"""([^""]+)"" (-?\d+\.\d\d)( per (?:hour|day))? \((adds|replaces)\)"))
        {
            _values[m.Groups[1].Value] = new ResourceOptionValue
            {
                Name = m.Groups[1].Value,
                Price = decimal.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture),
                PriceUnit = Patterns.PriceUnit(m.Groups[3].Value),
                PriceMode = m.Groups[4].Value == "adds" ? PriceMode.Adds : PriceMode.Replaces,
            };
        }

        await ResourceAsync(resource, r => (r.Price, r.PriceUnit) = (price, Patterns.PriceUnit(unit)));
    }

    private async Task PriceAsync(string unit, IEnumerable<string> values)
    {
        var resource = await LoadAsync(_resource!);
        var rates = PriceCalculator.Rates(resource, values.Select(v => _values[v]));
        _price = unit switch { "hour" => rates.PerHour, "day" => rates.PerDay, _ => rates.PerWeek };
    }

    [When(@"^the price per (hour|day|week) without option values is requested$")]
    public Task PriceWithout(string unit) => PriceAsync(unit, []);

    [When(@"^the price per (hour|day) with ""([^""]+)"" is requested$")]
    public Task PriceWith(string unit, string value) => PriceAsync(unit, [value]);

    [When(@"^the price per (hour|day) with ""([^""]+)"" and ""([^""]+)"" is requested$")]
    public Task PriceWithTwo(string unit, string first, string second) => PriceAsync(unit, [first, second]);

    [Then(@"^it is (\d+\.\d\d)$")]
    public void PriceIs(decimal price) => Assert.Equal(price, _price);

    // --- Rule check ---

    [When(@"^a booking for a user id that does not exist is checked$")]
    public async Task UnknownUser()
    {
        await ResourceAsync("Laser cutter");
        await UserAsync("anna", Permissions.BookResources);
        _issues = await driver.WithAsync<ResourceService, List<BookingIssue>?>(s =>
            s.CheckBookingAsync(driver.User("anna").Id, "no-such-user", driver.Resource(_resource!), service.At("13:00"), service.At("14:00"), []));
    }

    [Then(@"^only ""([^""]+)"" is reported$")]
    public void OnlyReported(string text) => Assert.Equal([ServiceSteps.Issue(text)], _issues!);

    [Given(@"^""Laser cutter"" bookable by all, slot length 30, minimum 60, ""Lab"" open Monday 12:00–20:00; the user holds ""Book resources""$")]
    public async Task AllRulesArranged()
    {
        var lab = await driver.CreateScheduleAsync(Hours("Lab", [DayOfWeek.Monday], "12:00", "20:00"));
        await ResourceAsync("Laser cutter", r => (r.SlotMinutes, r.MinDurationMinutes, r.DefaultScheduleId) = (30, 60, lab));
        await UserAsync("anna", Permissions.BookResources);
    }

    [When(@"^Monday (\d\d:\d\d)–(\d\d:\d\d) is checked$")]
    public Task Checked(string start, string end) => CheckAsync("anna", "anna", service.At(start), service.At(end));

    [Then(@"^no violation is reported$")]
    public void NoViolation() => Assert.Empty(_issues!);

    [Then(@"^""([^""]+)"" and ""([^""]+)"" are reported$")]
    public void BothReported(string first, string second) =>
        Assert.Equal([ServiceSteps.Issue(first), ServiceSteps.Issue(second)], _issues!);

    private async Task MaterialAsync()
    {
        var option = await driver.OptionAsync("Material",
            new ResourceOptionValue { Name = "PLA", Price = 0.5m },
            new ResourceOptionValue { Name = "rPLA", Price = 0.4m });
        await ResourceAsync("3D printer", r => r.Options = [new ResourceOptionAssignment { OptionId = option, Required = true }]);
        await UserAsync("anna", Permissions.BookResources);
    }

    [Given(@"^""3D printer"" with ""Material"" assigned as required$")]
    public Task MaterialRequired() => MaterialAsync();

    [When(@"^an interval without a ""Material"" value is checked$")]
    public Task WithoutMaterial() => CheckAsync("anna", "anna");

    [When(@"^a booking with ""(\w+)"" and ""(\w+)"" is checked$")]
    public async Task TwoValues(string first, string second)
    {
        await MaterialAsync();
        await using var db = await driver.DbAsync();
        var ids = await db.ResourceOptionValues.Where(v => v.Name == first || v.Name == second).Select(v => v.Id).ToListAsync();
        await CheckAsync("anna", "anna", ids);
    }

    // --- Delete ---

    private async Task DeleteAsync(string name)
    {
        _save = await driver.WithAsync<Slotter.Events.EventService, ResourceResult>(async s => await s.DeleteResourceAsync(await driver.AdministratorAsync(), driver.Resource(name)));
        Assert.True(_save.Succeeded, string.Join(", ", _save.Errors.Select(e => e.Code)));
    }

    [Given(@"^""([^""]+)"" uses option ""(\w+)""$")]
    public async Task UsesOption(string resource, string option)
    {
        var id = await driver.OptionAsync(option);
        await ResourceAsync(resource, r => r.Options = [new ResourceOptionAssignment { OptionId = id }]);
    }

    [When(@"^an authorized user deletes it and confirms$")]
    public Task DeletesIt() => DeleteAsync(_resource!);

    [Then(@"^""([^""]+)"" no longer exists and ""(\w+)"" still exists$")]
    public async Task GoneOptionRemains(string resource, string option)
    {
        await using var db = await driver.DbAsync();
        Assert.False(await db.Resources.AnyAsync(r => r.Name == resource));
        Assert.True(await db.ResourceOptions.AnyAsync(o => o.Name == option));
    }

    [Given(@"^""([^""]+)"" has two bookings$")]
    public async Task TwoBookings(string resource)
    {
        await ResourceAsync(resource);
        await UserAsync("jdoe", Permissions.BookResources);
        await driver.BookAsync("jdoe", resource, service.At("13:00"), service.At("14:00"));
        await driver.BookAsync("jdoe", resource, service.At("13:00", 1), service.At("14:00", 1));
    }

    [Then(@"^both bookings no longer exist$")]
    public async Task BothGone()
    {
        await using var db = await driver.DbAsync();
        Assert.Equal(0, await db.Bookings.CountAsync());
    }

    [Given(@"^a block for ""([^""]+)"" and ""([^""]+)""$")]
    public async Task BlockedTime(string first, string second)
    {
        await ResourceAsync(first);
        await ResourceAsync(second);
        _blockedTime = await driver.CreateBlockedTimeAsync([first, second], service.At("13:00", 1), service.At("14:00", 1), "Maintenance");
    }

    [When(@"^""([^""]+)"" is deleted$")]
    public Task IsDeleted(string resource) => DeleteAsync(resource);

    [Then(@"^the block remains for ""([^""]+)"" only$")]
    public async Task BlockedRemains(string resource)
    {
        await using var db = await driver.DbAsync();
        var blocked = await db.BlockedTimes.Include(b => b.Resources).ThenInclude(r => r.Resource).SingleAsync(b => b.Id == _blockedTime);
        Assert.Equal([resource], blocked.Resources.Select(r => r.Resource!.Name));
    }

    [When(@"^a user deletes ""([^""]+)""$")]
    public async Task UserDeletes(string resource)
    {
        await ResourceAsync(resource);
        await DeleteAsync(resource);
    }

    [Then(@"^the event log contains an entry naming the user and ""([^""]+)""$")]
    public async Task LogNames(string resource) =>
        Assert.Contains(await service.EventLogAsync(), e => e.Contains(resource) && e.Contains(SlotterDriver.AdminName));

    // --- Sets and members ---

    private BookingResult? _booking;
    private readonly List<BookingResult> _bookings = [];

    private async Task<BookingResult> BookAsync(string userName, string resource, DateTime start, DateTime end)
    {
        await UserAsync(userName, Permissions.BookResources);
        var request = new Slotter.Bookings.BookingRequest(driver.User(userName).Id, start, end, driver.Resource(resource), []);
        _booking = await driver.WithAsync<Slotter.Bookings.BookingService, BookingResult>(s => s.CreateAsync(driver.Principal(userName), request));
        _bookings.Add(_booking);
        return _booking;
    }

    private void ExpectBookingRejected()
    {
        Assert.NotNull(_booking);
        Assert.False(_booking.Succeeded, "The booking was saved.");
    }

    [Given(@"^the set ""([^""]+)"" with the members? ""([^""]+)""((?: and ""[^""]+"")?)$")]
    public async Task SetWithMembers(string set, string first, string second)
    {
        await driver.CreateSetAsync(set, second.Length == 0 ? [first] : [first, second[6..^1]]);
        _resource = set;
    }

    [Given(@"^the set ""([^""]+)"" without members$")]
    public async Task SetWithoutMembers(string set) => await driver.CreateSetAsync(set, []);

    [Given(@"^the set ""([^""]+)"" in group ""([^""]+)""$")]
    public async Task SetInGroup(string set, string group)
    {
        var groupId = await driver.GroupAsync(group);
        await driver.CreateSetAsync(set, [], r => r.GroupId = groupId);
    }

    [Given(@"^the member ""([^""]+)"" of the set ""([^""]+)""((?: in group ""[^""]+"")?)$")]
    public async Task MemberOfSet(string member, string set, string group)
    {
        var groupId = group.Length == 0 ? (int?)null : await driver.GroupAsync(group[11..^1]);
        await driver.CreateSetAsync(set, [member], r => r.GroupId = groupId);
        _resource = member;
    }

    [When(@"^an authorized user deletes ""([^""]+)""$")]
    public async Task DeletesNamed(string resource) =>
        _save = await driver.WithAsync<Slotter.Events.EventService, ResourceResult>(async s =>
            await s.DeleteResourceAsync(await driver.AdministratorAsync(), driver.Resource(resource)));

    [Then(@"^the (?:deletion|save) is rejected with the message that the set still has members$")]
    public void SetHasMembers() => ExpectRejected(ResourceIssueCodes.SetHasMembers);

    [When(@"^""(\w+)"" and ""(\w+)"" each book ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task EachBook(string first, string second, string resource, string start, string end)
    {
        await BookAsync(first, resource, service.At(start), service.At(end));
        await BookAsync(second, resource, service.At(start), service.At(end));
    }

    [Then(@"^both bookings are saved and a third booking at that time is rejected$")]
    public async Task ThirdRejected()
    {
        Assert.All(_bookings, b => Assert.True(b.Succeeded, string.Join(", ", b.Problems)));
        await BookAsync("ben", _resource!, service.At("13:00"), service.At("14:00"));
        Assert.Contains(_booking!.Problems, p => p.Code == BookingProblemCode.Conflict);
    }

    [When(@"^""(\w+)"" books ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task Books(string userName, string resource, string start, string end) =>
        await BookAsync(userName, resource, service.At(start), service.At(end));

    [Then(@"^the booking is rejected$")]
    public void BookingRejected() => ExpectBookingRejected();

    [When(@"^an authorized user saves the member ""([^""]+)"" with the option ""(\w+)""$")]
    public async Task SavesMemberWithOption(string member, string option)
    {
        var optionId = await driver.OptionAsync(option);
        await driver.CreateSetAsync("Prusa MK4", []);
        var resource = new Resource { Name = member, Kind = ResourceKind.Member, SetId = driver.Resource("Prusa MK4") };
        resource.Options.Add(new ResourceOptionAssignment { OptionId = optionId });
        await SaveAsync(resource);
    }

    [When(@"^an authorized user saves the member ""([^""]+)"" of ""([^""]+)""$")]
    public async Task SavesMember(string member, string set)
    {
        // Another group on input: the member takes the group of its set anyway.
        await SaveAsync(new Resource { Name = member, Kind = ResourceKind.Member, SetId = driver.Resource(set), GroupId = await driver.GroupAsync() });
        Assert.True(_save!.Succeeded, string.Join(", ", _save.Errors.Select(e => e.Code)));
    }

    [Then(@"^""([^""]+)"" belongs to ""([^""]+)""$")]
    public async Task BelongsTo(string member, string group) =>
        Assert.Equal(await driver.GroupAsync(group), (await LoadAsync(member)).GroupId);

    [Given(@"^""([^""]+)"" has a booking tomorrow$")]
    public async Task BookedTomorrow(string resource)
    {
        await ResourceAsync(resource);
        await UserAsync("jdoe", Permissions.BookResources);
        await driver.BookAsync("jdoe", resource, service.At("13:00", 1), service.At("14:00", 1));
    }

    [When(@"^an authorized user makes ""([^""]+)"" a member of the set ""([^""]+)""$")]
    public async Task MakesMember(string resource, string set)
    {
        await driver.CreateSetAsync(set, []);
        var loaded = (await driver.WithAsync<ResourceService, Resource?>(s => s.GetAsync(driver.Resource(resource))))!;
        (loaded.Kind, loaded.SetId) = (ResourceKind.Member, driver.Resource(set));
        await SaveAsync(loaded);
    }

    [When(@"^an authorized user makes ""([^""]+)"" a set$")]
    public async Task MakesSet(string resource)
    {
        var loaded = (await driver.WithAsync<ResourceService, Resource?>(s => s.GetAsync(driver.Resource(resource))))!;
        loaded.Kind = ResourceKind.Set;
        await SaveAsync(loaded);
    }

    [Then(@"^the save is rejected with the message that it has upcoming bookings$")]
    public void UpcomingBookings() => ExpectRejected(ResourceIssueCodes.HasUpcomingBookings);

    [When(@"^an authorized user makes (it|""[^""]+"") a single resource$")]
    public async Task MakesSingle(string resource)
    {
        var loaded = (await driver.WithAsync<ResourceService, Resource?>(s => s.GetAsync(driver.Resource(resource == "it" ? _resource! : resource.Trim('"')))))!;
        loaded.Kind = ResourceKind.Single;
        await SaveAsync(loaded);
    }

    [Then(@"^""([^""]+)"" can be booked with the settings of ""([^""]+)"" and ""([^""]+)"" has one instance less$")]
    public async Task SingleAgain(string member, string group, string set)
    {
        Assert.True(_save!.Succeeded, string.Join(", ", _save.Errors.Select(e => e.Code)));
        var groupId = await driver.GroupAsync(group);
        var resource = await LoadAsync(member);
        Assert.Equal((ResourceKind.Single, groupId, ResourceOverrides.None), (resource.Kind, resource.GroupId, resource.Overrides));
        await BookAsync("jdoe", member, service.At("13:00"), service.At("14:00"));
        Assert.True(_booking!.Succeeded, string.Join(", ", _booking.Problems));
        Assert.Equal(0, (await LoadAsync(set)).Instances);
    }

    // --- Self-booking ---

    [Given(@"^""Laser cutter"" restricted to ""Laser""; ""jdoe"" holds ""Laser"" and no role with ""Book resources""$")]
    public async Task PrepaymentArranged()
    {
        await LaserRoleAsync();
        await UserAsync("jdoe");
        await driver.AddToRoleAsync("jdoe", "Laser");
    }

    [When(@"^""(\w+)"" checks a booking for themselves$")]
    public async Task ChecksSelf(string userName) => await CheckAsync(userName, userName);

    [Given(@"^the same resource; ""anna"" holds ""Laser"" and ""Staff""; ""Staff"" holds ""Book resources""$")]
    public async Task AnnaArranged()
    {
        await LaserRoleAsync("anna");
        await RoleAsync("Staff", Permissions.BookResources);
        await driver.AddToRoleAsync("anna", "Staff");
    }

    [Given(@"^the same resource; ""(\w+)"" holds ""Laser"" and ""([^""]+)""; ""\2"" holds ""Book for others"" and not ""Book resources""$")]
    public async Task StaffArranged(string userName, string role)
    {
        await LaserRoleAsync(userName);
        await RoleAsync(role, Permissions.BookForOthers);
        await driver.AddToRoleAsync(userName, role);
    }

    [Given(@"^the same resource; ""max"" holds ""Staff"" and not ""Laser""$")]
    public async Task MaxArranged()
    {
        await LaserRoleAsync();
        await RoleAsync("Staff", Permissions.BookResources);
        await UserAsync("max");
        await driver.AddToRoleAsync("max", "Staff");
    }

    // --- Book without access ---

    [Given(@"^""Laser cutter"" restricted to ""Laser""; ""staff"" holds ""Book for others"" and ""Book without access""; ""max"" does not hold ""Laser""$")]
    public async Task OverrideArranged()
    {
        await LaserRoleAsync();
        await UserAsync("staff", Permissions.BookForOthers, Permissions.BookWithoutAccess);
        await UserAsync("max");
    }

    [Given(@"^""Resin"" restricted to ""Resin trained""; ""max"" does not hold it$")]
    public async Task ResinArranged()
    {
        var role = await RoleAsync("Resin trained");
        var option = await driver.OptionAsync("Material",
            new ResourceOptionValue { Name = "Resin", Price = 3m, UsableByAll = false, Roles = [new ResourceOptionValueRole { RoleId = role }] });
        await ResourceAsync("3D printer", r => r.Options = [new ResourceOptionAssignment { OptionId = option }]);
        await UserAsync("staff", Permissions.BookForOthers, Permissions.BookWithoutAccess);
        await UserAsync("max");
    }

    [When(@"^""(\w+)"" checks a booking with ""(\w+)"" for ""(\w+)""$")]
    public async Task ChecksWithValue(string booker, string value, string target)
    {
        await using var db = await driver.DbAsync();
        var id = await db.ResourceOptionValues.Where(v => v.Name == value).Select(v => v.Id).SingleAsync();
        await CheckAsync(booker, target, [id]);
    }

    [Given(@"^""(\w+)"" holds ""Book without access"" and not ""Book for others""$")]
    public async Task WithoutForOthers(string userName)
    {
        await ResourceAsync("Laser cutter");
        await UserAsync(userName, Permissions.BookResources, Permissions.BookWithoutAccess);
        await UserAsync("max");
    }

    // --- Cancellation deadline ---

    [When(@"^an authorized user creates a resource in ""([^""]+)"" without changing the (?:deadline|horizon)$")]
    public async Task CreatesWithDefault(string group)
    {
        await SaveAsync(new Resource { Name = "Laser cutter", GroupId = await driver.GroupAsync(group) });
        _resource = "Laser cutter";
    }

    // --- Settings from the group ---

    /// <summary>Saves group <paramref name="name"/> (opening hours "Lab", bookable by all) after <paramref name="change"/>.</summary>
    private async Task<int> GroupAsync(string name, Action<ResourceGroup> change)
    {
        var id = await driver.GroupAsync(name);
        var group = (await driver.WithAsync<ResourceGroupService, ResourceGroup?>(s => s.GetAsync(id)))!;
        change(group);
        var result = await driver.WithAsync<ResourceGroupService, ResourceResult>(async s => await s.SaveAsync(await driver.AdministratorAsync(), group));
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return id;
    }

    /// <summary>Resource <paramref name="name"/> in group <paramref name="groupId"/> that takes every setting from the group except those <paramref name="configure"/> sets.</summary>
    private async Task InGroupAsync(string name, int groupId, Action<Resource>? configure = null)
    {
        await driver.CreateResourceInGroupAsync(name, groupId, configure);
        _resource = name;
    }

    [Given(@"^group ""([^""]+)"" with cancellation deadline (\d+) minutes$")]
    public Task GroupWithDeadline(string group, int minutes) => GroupAsync(group, g => g.Defaults.CancellationDeadlineMinutes = minutes);

    [Given(@"^group ""([^""]+)"" with price (\d+\.\d\d) per hour$")]
    public Task GroupWithPrice(string group, decimal price) => GroupAsync(group, g => (g.Defaults.Price, g.Defaults.PriceUnit) = (price, PriceUnit.Hour));

    [Given(@"^group ""([^""]+)"" is lendable and ""([^""]+)"" in that group does not override the lending settings$")]
    public async Task LendableGroup(string group, string resource) =>
        await InGroupAsync(resource, await GroupAsync(group, g => g.Defaults.Lendable = true));

    [When(@"^""(\w+)"" books ""([^""]+)""$")]
    public async Task BooksAnHour(string userName, string resource) =>
        await BookAsync(userName, resource, service.At("13:00"), service.At("14:00"));

    [Then(@"^the booking is a loan$")]
    public async Task IsLoan()
    {
        Assert.True(_booking!.Succeeded, string.Join(", ", _booking.Problems));
        await using var db = await driver.DbAsync();
        Assert.True((await db.Bookings.SingleAsync(b => b.Id == _booking.Id)).IsLoan);
    }

    [When(@"^an authorized user saves ""([^""]+)"" in ""([^""]+)"" without overriding the price$")]
    public async Task SavesInGroup(string resource, string group) =>
        await SaveAsync(new Resource { Name = resource, GroupId = await driver.GroupAsync(group) });

    [Given(@"^""([^""]+)"" and ""([^""]+)"" in group ""([^""]+)"" with default schedule ""Lab""; ""\2"" overrides the opening hours with ""(\w+)""$")]
    public async Task TwoInGroup(string first, string second, string group, string schedule)
    {
        var id = await driver.GroupAsync(group);
        var own = await ScheduleAsync(schedule, "07:00", "22:00", DayOfWeek.Monday);
        await InGroupAsync(first, id);
        await InGroupAsync(second, id, r => r.DefaultScheduleId = own);
    }

    [When(@"^the default schedule of ""([^""]+)"" is changed to ""(\w+)""$")]
    public async Task ScheduleChanged(string group, string schedule)
    {
        var id = await ScheduleAsync(schedule, "07:00", "22:00", DayOfWeek.Monday);
        await GroupAsync(group, g => g.DefaultScheduleId = id);
    }

    [Then(@"^the default schedule of ""([^""]+)"" is ""(\w+)"" and that of ""([^""]+)"" is ""(\w+)""$")]
    public async Task DefaultSchedules(string first, string firstSchedule, string second, string secondSchedule)
    {
        Assert.Equal(driver.Schedule(firstSchedule), (await LoadAsync(first)).DefaultScheduleId);
        Assert.Equal(driver.Schedule(secondSchedule), (await LoadAsync(second)).DefaultScheduleId);
    }

    [Given(@"^group ""([^""]+)"" is restricted to role ""(\w+)"" and ""([^""]+)"" in that group (does not override the access|overrides the access with all signed-in users)$")]
    public async Task RestrictedGroup(string group, string role, string resource, string access)
    {
        var roleId = await RoleAsync(role);
        var id = await GroupAsync(group, g => (g.Defaults.BookableByAll, g.AccessRoles) = (false, [new ResourceGroupRole { RoleId = roleId }]));
        await InGroupAsync(resource, id, access.StartsWith("overrides", StringComparison.Ordinal) ? r => r.BookableByAll = true : null);
    }

    [Given(@"^group ""([^""]+)"" with default schedule ""Lab"" and role schedule ""(\w+)"" → ""(\w+)""; ""([^""]+)"" overrides the opening hours with default schedule ""(\w+)"" and no role schedule$")]
    public async Task GroupRoleSchedule(string group, string role, string roleSchedule, string resource, string own)
    {
        var roleId = await RoleAsync(role, Permissions.BookResources);
        var building = await ScheduleAsync(roleSchedule, "07:00", "22:00", DayOfWeek.Monday);
        var workshop = await ScheduleAsync(own, "07:00", "22:00", DayOfWeek.Monday);
        var id = await GroupAsync(group, g => g.RoleSchedules = [new ResourceGroupRoleSchedule { RoleId = roleId, ScheduleId = building }]);
        await InGroupAsync(resource, id, r => r.DefaultScheduleId = workshop);
    }

    [Given(@"^""([^""]+)"" in group ""([^""]+)"" with cancellation deadline (\d+) minutes$")]
    public async Task InGroupWithDeadline(string resource, string group, int minutes) =>
        await InGroupAsync(resource, await GroupAsync(group, g => g.Defaults.CancellationDeadlineMinutes = minutes));

    [When(@"^the cancellation deadline of ""([^""]+)"" is changed to (\d+) minutes$")]
    public Task DeadlineChanged(string group, int minutes) => GroupAsync(group, g => g.Defaults.CancellationDeadlineMinutes = minutes);

    [Given(@"^""([^""]+)"" in group ""([^""]+)"" with slot length (\d+) minutes$")]
    public async Task InGroupWithSlot(string resource, string group, int minutes) =>
        await InGroupAsync(resource, await GroupAsync(group, g => g.Defaults.SlotMinutes = minutes));

    [When(@"^the slot length of ""([^""]+)"" is changed to (\d+) minutes$")]
    public Task SlotChanged(string group, int minutes) => GroupAsync(group, g => g.Defaults.SlotMinutes = minutes);

    [Then(@"^the resource has the slot length (\d+) minutes$")]
    public async Task HasSlot(int minutes) => Assert.Equal(minutes, (await LoadAsync(_resource!)).SlotMinutes);

    [Given(@"^""([^""]+)"" overrides the price with (\d+\.\d\d) per hour in group ""([^""]+)"" with price (\d+\.\d\d) per hour$")]
    public async Task OverridesPrice(string resource, decimal own, string group, decimal groupPrice)
    {
        var id = await GroupAsync(group, g => (g.Defaults.Price, g.Defaults.PriceUnit) = (groupPrice, PriceUnit.Hour));
        await InGroupAsync(resource, id, r => (r.Price, r.PriceUnit) = (own, PriceUnit.Hour));
    }

    [When(@"^the price override of ""([^""]+)"" is turned off and the price of ""([^""]+)"" is changed to (\d+\.\d\d) per hour$")]
    public async Task OverrideOff(string resource, string group, decimal price)
    {
        var loaded = (await driver.WithAsync<ResourceService, Resource?>(s => s.GetAsync(driver.Resource(resource))))!;
        loaded.Overrides &= ~ResourceOverrides.Price;
        Assert.True((await SaveAsync(loaded)).Succeeded);
        await GroupAsync(group, g => g.Defaults.Price = price);
    }

    [When(@"^the applicable schedules of ""([^""]+)"" for a holder of ""(\w+)"" are determined$")]
    public async Task ApplicableOfResource(string resource, string role)
    {
        _resource = resource;
        await ApplicableForHolder(role);
    }

    [Then(@"^the resource has the cancellation deadline (\d+) minutes$")]
    public async Task HasDeadline(int minutes) => Assert.Equal(minutes, (await LoadAsync(_resource!)).CancellationDeadlineMinutes);

    [When(@"^a resource is saved with cancellation deadline (-?\d+)$")]
    public Task SavedWithDeadline(int minutes) => SaveNewAsync(r => r.CancellationDeadlineMinutes = minutes);

    // --- Booking horizon ---

    [Given(@"^group ""([^""]+)"" with booking horizon (\d+) minutes$")]
    public Task GroupWithHorizon(string group, int minutes) => GroupAsync(group, g => g.Defaults.BookingHorizonMinutes = minutes);

    [Given(@"^group ""([^""]+)"" with booking horizon (\d+) minutes and ""([^""]+)"" in that group overrides the booking horizon with an empty value$")]
    public async Task OverridesHorizonEmpty(string group, int minutes, string resource) =>
        await InGroupAsync(resource, await GroupAsync(group, g => g.Defaults.BookingHorizonMinutes = minutes), r => r.BookingHorizonMinutes = null);

    [When(@"^the booking horizon of ""([^""]+)"" is determined$")]
    public void HorizonDetermined(string resource) => _resource = resource;

    [Then(@"^""([^""]+)"" has no booking horizon$")]
    public async Task HasNoHorizon(string resource) => Assert.Null((await LoadAsync(resource)).BookingHorizonMinutes);

    [Then(@"^the resource has the booking horizon (\d+) minutes$")]
    public async Task HasHorizon(int minutes) => Assert.Equal(minutes, (await LoadAsync(_resource!)).BookingHorizonMinutes);

    [When(@"^a resource is saved with booking horizon (-?\d+)$")]
    public Task SavedWithHorizon(int minutes) => SaveNewAsync(r => r.BookingHorizonMinutes = minutes);
}
