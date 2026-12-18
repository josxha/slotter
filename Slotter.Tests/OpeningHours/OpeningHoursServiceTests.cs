using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.OpeningHours;
using Slotter.Tests.Data;
using static Slotter.Tests.OpeningHours.ScheduleBuilder;

namespace Slotter.Tests.OpeningHours;

public sealed class OpeningHoursServiceTests : IDisposable
{
    private readonly TestDatabase _database = TestDatabase.Create();
    private readonly ServiceProvider _services;
    private readonly OpeningHoursService _service;
    private readonly Factory _factory;

    private static readonly ClaimsPrincipal Actor =
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "u1"), new Claim(ClaimTypes.Name, "anna")], "Test"));

    public OpeningHoursServiceTests()
    {
        _services = TestDatabase.Services(_database.ConnectionString);
        _factory = new Factory(_services);
        _service = new OpeningHoursService(_factory, Options.Create(new OpeningHoursOptions()),
            new EventRecorder(_factory, TimeProvider.System, NullLogger<EventRecorder>.Instance),
            new Slotter.Bookings.LocalClock(TimeProvider.System, Options.Create(new OpeningHoursOptions())));
    }

    public void Dispose()
    {
        _services.Dispose();
        _database.Dispose();
    }

    /// <summary>A new context per call from the test services (they carry the Identity schema the model needs).</summary>
    private sealed class Factory(IServiceProvider services) : IDbContextFactory<ApplicationDbContext>
    {
        public ApplicationDbContext CreateDbContext() =>
            new(services.GetRequiredService<DbContextOptions<ApplicationDbContext>>());
    }

    private static OpeningHoursSchedule New(string name) => new() { Name = name };

    private async Task<int> CreateAsync(OpeningHoursSchedule s)
    {
        var result = await _service.SaveAsync(Actor, s);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id!.Value;
    }

    [Fact]
    public async Task Create_and_load_with_windows_exceptions_and_parent()
    {
        var buildingId = await CreateAsync(New("Building").Open(DayOfWeek.Monday, "07:00", "18:00").Closed("Christmas break", D("2027-12-23"), D("2028-01-06")));
        var lab = New("Lab").Open(DayOfWeek.Monday, "13:45", "18:30").Open(DayOfWeek.Monday, "12:30", "13:15");
        lab.ParentScheduleId = buildingId;
        lab.ValidFrom = D("2027-03-01");
        var labId = await CreateAsync(lab);

        var loaded = await _service.GetAsync(labId);

        Assert.NotNull(loaded);
        Assert.Equal("Building", loaded.ParentSchedule?.Name);
        Assert.Equal(D("2027-03-01"), loaded.ValidFrom);
        Assert.Equal([W("12:30", "13:15"), W("13:45", "18:00")], OpeningHoursCalculator.GetDay(loaded, D("2027-03-01")).Windows);
        Assert.True(OpeningHoursCalculator.GetDay(loaded, D("2027-12-27")).IsClosed);
    }

    [Fact]
    public async Task List_sorted_by_name()
    {
        await CreateAsync(New("Lab"));
        await CreateAsync(New("Building"));
        Assert.Equal(["Building", "Lab"], (await _service.GetAllAsync()).Select(s => s.Name));
    }

    [Fact]
    public async Task Duplicate_name_rejected()
    {
        await CreateAsync(New("Lab"));
        var result = await _service.SaveAsync(Actor, New(" lab "));
        Assert.Contains(result.Errors, e => e.Code == ScheduleIssueCodes.NameDuplicate);
    }

    [Fact]
    public async Task Update_replaces_windows_and_exceptions()
    {
        var id = await CreateAsync(New("Lab").Open(DayOfWeek.Monday, "09:00", "12:00").Closed("Labour Day", D("2027-05-01")));
        var edit = (await _service.GetAsync(id))!;
        edit.WeeklyWindows.Clear();
        edit.Open(DayOfWeek.Tuesday, "10:00", "11:00");
        edit.Exceptions.Clear();
        edit.Name = "Lab 2";

        Assert.True((await _service.SaveAsync(Actor, edit)).Succeeded);

        var loaded = (await _service.GetAsync(id))!;
        Assert.Equal("Lab 2", loaded.Name);
        Assert.Equal([DayOfWeek.Tuesday], loaded.WeeklyWindows.Select(w => w.DayOfWeek));
        Assert.Empty(loaded.Exceptions);
    }

    [Fact]
    public async Task Invalid_input_is_not_saved()
    {
        var result = await _service.SaveAsync(Actor, New("Lab").Open(DayOfWeek.Tuesday, "09:00", "12:00").Open(DayOfWeek.Tuesday, "11:30", "14:00"));
        Assert.False(result.Succeeded);
        Assert.Empty(await _service.GetAllAsync());
    }

    [Fact]
    public async Task Self_parent_rejected()
    {
        var id = await CreateAsync(New("Lab"));
        var edit = (await _service.GetAsync(id))!;
        edit.ParentScheduleId = id;
        Assert.Contains((await _service.SaveAsync(Actor, edit)).Errors, e => e.Code == ScheduleIssueCodes.ParentSelf);
    }

    [Fact]
    public async Task Indirect_cycle_rejected()
    {
        var buildingId = await CreateAsync(New("Building"));
        var lab = New("Lab");
        lab.ParentScheduleId = buildingId;
        var labId = await CreateAsync(lab);

        var building = (await _service.GetAsync(buildingId))!;
        building.ParentScheduleId = labId;
        Assert.Contains((await _service.SaveAsync(Actor, building)).Errors, e => e.Code == ScheduleIssueCodes.ParentCycle);
    }

    [Fact]
    public async Task Save_returns_hint_for_windows_outside_parent()
    {
        var buildingId = await CreateAsync(New("Building").Open(DayOfWeek.Monday, "07:00", "18:00"));
        var lab = New("Lab").Open(DayOfWeek.Monday, "12:30", "18:30");
        lab.ParentScheduleId = buildingId;

        var result = await _service.SaveAsync(Actor, lab);

        Assert.True(result.Succeeded);
        Assert.Contains(result.Hints, h => h.Code == ScheduleIssueCodes.WindowOutsideParent);
    }

    [Fact]
    public async Task Delete_parent_rejected_naming_dependents()
    {
        var buildingId = await CreateAsync(New("Building"));
        var lab = New("Lab");
        lab.ParentScheduleId = buildingId;
        await CreateAsync(lab);

        var result = await _service.DeleteAsync(Actor, buildingId);

        var error = Assert.Single(result.Errors);
        Assert.Equal(DeleteIssueCodes.ScheduleInUse, error.Code);
        Assert.Equal("Lab", error.Args[1]);
        Assert.NotNull(await _service.GetAsync(buildingId));
    }

    [Fact]
    public async Task Unknown_schedule_is_not_found()
    {
        Assert.Equal(DeleteIssueCodes.ScheduleNotFound, Assert.Single((await _service.SaveAsync(Actor, new OpeningHoursSchedule { Id = 999, Name = "Lab" })).Errors).Code);
        Assert.Equal(DeleteIssueCodes.ScheduleNotFound, Assert.Single((await _service.DeleteAsync(Actor, 999)).Errors).Code);
    }

    [Fact]
    public async Task Delete_unused_removes_schedule_with_children()
    {
        var id = await CreateAsync(New("Lab").Open(DayOfWeek.Monday, "09:00", "12:00").Special("Open day", D("2027-05-07"), D("2027-05-07"), ("10:00", "18:00")));

        Assert.True((await _service.DeleteAsync(Actor, id)).Succeeded);

        Assert.Null(await _service.GetAsync(id));
        await using var db = _factory.CreateDbContext();
        Assert.Equal(0, await db.Set<WeeklyTimeWindow>().CountAsync());
        Assert.Equal(0, await db.Set<OpeningHoursException>().CountAsync());
        Assert.Equal(0, await db.Set<ExceptionTimeWindow>().CountAsync());
    }

    [Fact]
    public async Task Get_loads_whole_parent_chain()
    {
        var campusId = await CreateAsync(New("Campus").Open(DayOfWeek.Monday, "08:00", "16:00"));
        var building = New("Building").Open(DayOfWeek.Monday, "07:00", "18:00");
        building.ParentScheduleId = campusId;
        var buildingId = await CreateAsync(building);
        var lab = New("Lab").Open(DayOfWeek.Monday, "12:30", "18:30");
        lab.ParentScheduleId = buildingId;
        var labId = await CreateAsync(lab);
        await CreateAsync(New("Unrelated"));

        var loaded = (await _service.GetAsync(labId))!;

        Assert.Equal("Campus", loaded.ParentSchedule?.ParentSchedule?.Name);
        Assert.Equal([W("12:30", "16:00")], OpeningHoursCalculator.GetDay(loaded, D("2027-03-01")).Windows);
    }

    [Fact]
    public async Task Interval_check_by_schedule_id()
    {
        var id = await CreateAsync(New("Lab").Open(DayOfWeek.Monday, "12:30", "13:15").Open(DayOfWeek.Monday, "13:45", "18:30"));
        Assert.True(await _service.IsWithinOpeningHoursAsync(id, T("2027-03-01 14:00"), T("2027-03-01 15:00")));
        Assert.False(await _service.IsWithinOpeningHoursAsync(id, T("2027-03-01 13:00"), T("2027-03-01 14:00")));
        Assert.False(await _service.IsWithinOpeningHoursAsync(999, T("2027-03-01 14:00"), T("2027-03-01 15:00")));
    }

    [Fact]
    public async Task Week_preview_has_seven_days()
    {
        var id = await CreateAsync(New("Lab").Open(DayOfWeek.Monday, "09:00", "12:00").Closed("Easter Monday", D("2027-03-29")));
        var week = await _service.GetWeekAsync(id, D("2027-03-29"));
        Assert.Equal(7, week.Count);
        Assert.Equal("Easter Monday", week[0].ExceptionReason);
        Assert.True(week[0].IsClosed);
    }

    [Fact]
    public async Task Changes_are_recorded_with_actor_and_schedule()
    {
        var id = (await _service.SaveAsync(Actor, New("Lab"))).Id!.Value;
        var edit = (await _service.GetAsync(id))!;
        Assert.True((await _service.SaveAsync(Actor, edit)).Succeeded);
        Assert.True((await _service.DeleteAsync(Actor, id)).Succeeded);
        Assert.False((await _service.DeleteAsync(Actor, id)).Succeeded);

        await using var db = _factory.CreateDbContext();
        var events = await db.EventLogEntries.OrderBy(e => e.Id).ToListAsync();
        Assert.Equal(
            [EventTypes.OpeningHours.ScheduleCreated, EventTypes.OpeningHours.ScheduleChanged, EventTypes.OpeningHours.ScheduleDeleted],
            events.Select(e => e.Type));
        Assert.All(events, e => Assert.Equal(("anna", "u1", SubjectTypes.OpeningHoursSchedule, id.ToString(), "Lab"),
            (e.ActorName, e.ActorUserId, e.SubjectType, e.SubjectId, e.SubjectName)));
    }
}
