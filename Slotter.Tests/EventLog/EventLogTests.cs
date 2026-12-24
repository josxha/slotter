using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slotter.Configuration;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.EventLog;

public sealed class EventLogTests : IDisposable
{
    private readonly AccessControlFixture _f = new();

    public void Dispose() => _f.Dispose();

    private async Task RecordAsync(EventRecord record)
    {
        using var scope = _f.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IEventRecorder>().RecordAsync(record);
    }

    private static EventRecord Info(EventCategory category = EventCategory.Roles, string type = EventTypes.Roles.Created,
        EventActor? actor = null, EventSubject? subject = null, EventLevel level = EventLevel.Information) =>
        new(level, category, type, actor, subject);

    [Fact]
    public async Task Recorded_event_keeps_names_after_account_deletion()
    {
        var anna = await _f.CreateUserAsync("anna");
        var ben = await _f.CreateUserAsync("ben");
        await RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Roles, EventTypes.Roles.MemberAdded,
            EventActor.From(ben), EventSubject.User(anna), new Dictionary<string, string> { [EventDetailKeys.Role] = "HiWi" }));

        using (var scope = _f.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.DeleteAsync((await users.FindByIdAsync(ben.Id))!)).Succeeded);
        }

        var e = (await _f.EventsAsync()).Single(x => x.Type == EventTypes.Roles.MemberAdded);
        Assert.Equal(("ben", ben.Id, SubjectTypes.User, anna.Id, "anna", "HiWi"),
            (e.ActorName, e.ActorUserId, e.SubjectType, e.SubjectId, e.SubjectName, e.Details[EventDetailKeys.Role]));
        Assert.Equal(_f.Time.GetUtcNow().UtcDateTime, e.OccurredAt);
    }

    [Fact]
    public async Task Event_is_mirrored_to_the_technical_log()
    {
        await RecordAsync(Info(actor: new EventActor("1", "anna"), subject: new EventSubject(SubjectTypes.Role, "r", "HiWi")));
        Assert.Contains(_f.Logs, l => l.Contains("Roles.Created") && l.Contains("anna") && l.Contains("HiWi"));
    }

    [Fact]
    public async Task Storage_failure_does_not_throw_and_is_logged()
    {
        var logs = new List<string>();
        var recorder = new EventRecorder(new FailingFactory(), TimeProvider.System, new ListLogger<EventRecorder>(logs));
        await recorder.RecordAsync(Info());
        Assert.Contains(logs, l => l.StartsWith("Could not store event Roles.Created", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Account_creation_and_deletion_are_recorded()
    {
        var user = await _f.CreateUserAsync("anna");
        using (var scope = _f.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            await _f.CreateUserAsync("ben");
            var ben = (await users.FindByNameAsync("ben"))!;
            Assert.True((await users.DeleteAsync(ben)).Succeeded);
        }

        var events = (await _f.EventsAsync()).Where(e => e.Category == EventCategory.Authentication).ToList();
        Assert.Equal(
            [(EventTypes.Authentication.AccountCreated, "anna"), (EventTypes.Authentication.AccountCreated, "ben"), (EventTypes.Authentication.AccountDeleted, null)],
            events.Select(e => (e.Type, e.SubjectName)));
        Assert.Equal(events[1].SubjectId, events[2].SubjectId);
        Assert.Equal(nameof(LoginMethod.Password), events[0].Details[EventDetailKeys.Method]);
        Assert.Equal(user.Id, events[0].SubjectId);
    }

    [Fact]
    public async Task Rejected_deletion_of_last_administrator_is_not_recorded()
    {
        var admin = await _f.CreateUserAsync("admin");
        using var scope = _f.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.False((await users.DeleteAsync((await users.FindByIdAsync(admin.Id))!)).Succeeded);
        Assert.DoesNotContain(await _f.EventsAsync(), e => e.Type == EventTypes.Authentication.AccountDeleted);
    }

    [Fact]
    public async Task Unhandled_exception_is_recorded_without_stack_trace_and_rethrown()
    {
        var context = new DefaultHttpContext { TraceIdentifier = "trace-1" };
        context.Request.Path = "/opening-hours/7";
        var middleware = new UnhandledExceptionRecorder(_ => throw new InvalidOperationException("boom"));

        using (var scope = _f.Services.CreateScope())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                middleware.InvokeAsync(context, scope.ServiceProvider.GetRequiredService<IEventRecorder>()));
        }

        var e = (await _f.EventsAsync()).Single();
        Assert.Equal((EventLevel.Error, EventCategory.System, EventTypes.System.UnhandledException, "/opening-hours/7", "trace-1"),
            (e.Level, e.Category, e.Type, e.Details[EventDetailKeys.Path], e.RequestId));
        Assert.Equal(typeof(InvalidOperationException).FullName, e.Details[EventDetailKeys.ExceptionType]);
        Assert.DoesNotContain(e.Details.Values, v => v.Contains("boom") || v.Contains(" at "));
    }

    [Fact]
    public async Task Unhandled_exception_of_a_calendar_feed_is_recorded_without_the_token()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/calendar/secret-token.ics";
        var middleware = new UnhandledExceptionRecorder(_ => throw new TimeoutException());

        using (var scope = _f.Services.CreateScope())
        {
            await Assert.ThrowsAsync<TimeoutException>(() =>
                middleware.InvokeAsync(context, scope.ServiceProvider.GetRequiredService<IEventRecorder>()));
        }

        Assert.Equal("/calendar/{token}", (await _f.EventsAsync()).Single().Details[EventDetailKeys.Path]);
    }

    [Fact]
    public async Task Aborted_request_is_not_recorded()
    {
        using var aborted = new CancellationTokenSource();
        await aborted.CancelAsync();
        var context = new DefaultHttpContext { RequestAborted = aborted.Token };
        var middleware = new UnhandledExceptionRecorder(_ => throw new OperationCanceledException(aborted.Token));

        using (var scope = _f.Services.CreateScope())
        {
            await Assert.ThrowsAsync<OperationCanceledException>(() =>
                middleware.InvokeAsync(context, scope.ServiceProvider.GetRequiredService<IEventRecorder>()));
        }

        Assert.Empty(await _f.EventsAsync());
    }

    [Fact]
    public async Task Request_id_is_stored_only_when_given()
    {
        await RecordAsync(Info());
        Assert.Null(Assert.Single(await _f.EventsAsync()).RequestId);
    }

    [Fact]
    public async Task Retention_deletes_only_older_events()
    {
        await RecordAsync(Info(type: "Old"));
        _f.Time.Advance(TimeSpan.FromDays(2));
        await RecordAsync(Info(type: "Young"));
        _f.Time.Advance(TimeSpan.FromDays(89));

        var deleted = await _f.Services.GetRequiredService<EventLogRetentionService>().CleanupAsync();

        Assert.Equal(1, deleted);
        Assert.Equal(["Young"], (await _f.EventsAsync()).Select(e => e.Type));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(3650, true)]
    [InlineData(3651, false)]
    public async Task Retention_days_are_validated(int days, bool valid)
    {
        // Same registration as the application, including ValidateOnStart (checked by the startup validator).
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["EventLog:RetentionDays"] = days.ToString(CultureInfo.InvariantCulture) })
            .Build();
        using var provider = new ServiceCollection().AddAppSettings(configuration).BuildServiceProvider();
        var validate = () => provider.GetRequiredService<IAsyncStartupValidator>().ValidateAsync();
        if (valid)
        {
            await validate();
            Assert.Equal(days, provider.GetRequiredService<IOptions<EventLogOptions>>().Value.RetentionDays);
        }
        else
        {
            Assert.Contains("EventLog:RetentionDays", (await Assert.ThrowsAsync<OptionsValidationException>(validate)).Message);
        }
    }

    private sealed class FailingFactory : IDbContextFactory<ApplicationDbContext>
    {
        public ApplicationDbContext CreateDbContext() => throw new InvalidOperationException("database unavailable");
    }

    private sealed class ListLogger<T>(List<string> logs) : Microsoft.Extensions.Logging.ILogger<T>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter) => logs.Add(formatter(state, exception));
    }
}
