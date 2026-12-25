using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Announcements;
using Slotter.Data;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Tests.Bookings;

namespace Slotter.Tests.Announcements;

/// <summary>"jdoe", "anna", "ben" and "assistant" have email addresses, "admin" has none. Today is Wednesday 2027-03-10.</summary>
public sealed class AnnouncementEmailTests : BookingTestBase
{
    private static readonly DateTime Now = new(2027, 3, 10, 9, 0, 0);

    private readonly AnnouncementService _service;

    public AnnouncementEmailTests()
    {
        _service = Scope.ServiceProvider.GetRequiredService<AnnouncementService>();
        F.Time.SetLocal(Now);
    }

    private static Announcement New(AnnouncementAudience audience = AnnouncementAudience.Everyone, params string[] roles) => new()
    {
        Title = "Closed on Friday",
        Text = "The lab is closed.\nBack on Monday.",
        Audience = audience,
        Roles = roles.Select(r => new AnnouncementRole { RoleId = r }).ToList(),
    };

    private async Task<int> SaveAsync(Announcement announcement, AnnouncementEmail? email)
    {
        var result = await _service.SaveAsync(Admin, announcement, email);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id!.Value;
    }

    private List<string> Recipients() => F.Emails.Sent.Where(m => m.Type == EmailTypes.Announcement).Select(m => m.To.User!.UserName!).Order().ToList();

    private async Task UpdateUserAsync(ApplicationUser user, Action<ApplicationUser> change)
    {
        await using var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        change(await db.Users.SingleAsync(u => u.Id == user.Id));
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Role_audience_gets_title_and_text_and_the_send_is_stored_and_logged()
    {
        await InitAsync();

        var id = await SaveAsync(New(AnnouncementAudience.Roles, StaffRole), new AnnouncementEmail());

        var message = Assert.Single(F.Emails.Sent);
        Assert.Equal(("assistant@example.org", "Closed on Friday"), (message.To.Address, message.Subject));
        Assert.Contains("The lab is closed.\nBack on Monday.", message.TextBody);
        Assert.Contains("https://slotter.example.org/", message.TextBody);
        var saved = (await _service.GetAsync(id))!;
        Assert.Equal((Now.AddHours(-1), 1), (saved.EmailSentAt!.Value, saved.EmailRecipients!.Value));
        var entry = Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Announcements.Sent);
        Assert.Equal(("Closed on Friday", "1"), (entry.SubjectName, entry.Details[EventDetailKeys.Count]));
    }

    [Fact]
    public async Task Each_recipient_gets_the_email_in_their_language()
    {
        await InitAsync();
        await PreferAsync(Jdoe, "en");
        await PreferAsync(Anna, "de");

        await InCultureAsync("de", () => SaveAsync(New(), new AnnouncementEmail()));

        string Body(string user) => F.Emails.Sent.Single(m => m.To.User!.UserName == user).TextBody;
        Assert.StartsWith("Hello John Doe,", Body("jdoe"));
        Assert.StartsWith("Hallo Anna Berg,", Body("anna"));
        Assert.StartsWith("Hallo", Body("ben"));
    }

    [Fact]
    public async Task Everyone_and_signed_in_reach_all_active_accounts_with_email()
    {
        await InitAsync();
        await UpdateUserAsync(Ben, u => u.IsDeactivated = true);

        await SaveAsync(New(AnnouncementAudience.SignedIn), new AnnouncementEmail());

        Assert.Equal(["anna", "assistant", "jdoe"], Recipients());
    }

    [Fact]
    public async Task Signed_in_users_role_reaches_all_active_accounts_with_email()
    {
        await InitAsync();
        await UpdateUserAsync(Ben, u => u.IsDeactivated = true);

        await SaveAsync(New(AnnouncementAudience.Roles, Slotter.Authorization.BuiltInRoles.SignedInUsersId), new AnnouncementEmail());

        Assert.Equal(["anna", "assistant", "jdoe"], Recipients());
    }

    [Fact]
    public async Task Unconfirmed_email_addresses_get_nothing()
    {
        await InitAsync();
        await UpdateUserAsync(Anna, u => u.EmailConfirmed = false);

        await SaveAsync(New(), new AnnouncementEmail());

        Assert.Equal(["assistant", "ben", "jdoe"], Recipients());
    }

    [Fact]
    public async Task Active_days_ignore_old_bookings_events_outside_the_period_and_uncompleted_registrations()
    {
        await InitAsync();
        foreach (var user in new[] { Jdoe, Anna, Ben, Assistant })
        {
            await UpdateUserAsync(user, u => u.LastActivityAt = Now.AddDays(-200));
        }

        // A booking for tomorrow, made 100 days ago.
        var laser = await CreateResourceAsync("Laser cutter");
        await using (var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            var id = await BookAsync(Anna, At(Now.Date.AddDays(1), "13:00"), At(Now.Date.AddDays(1), "14:00"), laser);
            (await db.Bookings.SingleAsync(b => b.Id == id)).CreatedAt = Now.AddDays(-100);

            async Task RegisterAsync(ApplicationUser user, DateTime start, DateTime? completedAt)
            {
                var ev = new Event { Name = "Workshop", Start = start, End = start.AddHours(2), CreatedAt = Now, ChangedAt = Now };
                db.Events.Add(ev);
                await db.SaveChangesAsync();
                db.EventRegistrations.Add(new EventRegistration
                {
                    EventId = ev.Id, UserId = user.Id, RegisteredAt = Now, ScheduledAt = Now, CompletedAt = completedAt, Culture = "en",
                });
                await db.SaveChangesAsync();
            }

            await RegisterAsync(Ben, Now.AddDays(-100), Now.AddDays(-100));
            await RegisterAsync(Ben, Now.AddDays(3), Now);
            await RegisterAsync(Assistant, Now.AddDays(-3), null);
        }

        await SaveAsync(New(), new AnnouncementEmail(90));

        Assert.Empty(Recipients());
    }

    [Fact]
    public async Task Email_disabled_stores_and_logs_nothing()
    {
        await InitAsync();
        F.Email.Enabled = false;

        var id = await SaveAsync(New(), new AnnouncementEmail());

        Assert.Equal(0, F.Emails.Attempts);
        Assert.Null((await _service.GetAsync(id))!.EmailSentAt);
        Assert.DoesNotContain(await F.EventsAsync(), e => e.Type == EventTypes.Announcements.Sent);
    }

    [Fact]
    public async Task Sending_stops_after_failures_in_a_row()
    {
        await InitAsync();
        F.Emails.Succeed = false;

        var id = await SaveAsync(New(), new AnnouncementEmail());

        Assert.Equal(AnnouncementEmailSender.MaxFailuresInARow, F.Emails.Attempts);
        Assert.Equal(0, (await _service.GetAsync(id))!.EmailRecipients);
    }

    [Fact]
    public async Task Active_days_count_last_activity_bookings_and_attended_events()
    {
        await InitAsync();
        await UpdateUserAsync(Jdoe, u => u.LastActivityAt = Now.AddDays(-10));
        await UpdateUserAsync(Ben, u => u.LastActivityAt = Now.AddDays(-200));
        await UpdateUserAsync(Assistant, u => u.LastActivityAt = Now.AddDays(-200));
        var laser = await CreateResourceAsync("Laser cutter");
        await BookAsync(Anna, At(Now.Date.AddDays(1), "13:00"), At(Now.Date.AddDays(1), "14:00"), laser);
        await using (var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            var ev = new Event
            {
                Name = "Workshop", Start = Now.AddDays(-3), End = Now.AddDays(-3).AddHours(2), CreatedAt = Now, ChangedAt = Now,
            };
            db.Events.Add(ev);
            await db.SaveChangesAsync();
            db.EventRegistrations.Add(new EventRegistration
            {
                EventId = ev.Id, UserId = Assistant.Id, RegisteredAt = Now, ScheduledAt = Now, CompletedAt = Now, Culture = "en",
            });
            await db.SaveChangesAsync();
        }

        await SaveAsync(New(), new AnnouncementEmail(90));

        Assert.Equal(["anna", "assistant", "jdoe"], Recipients());
    }

    [Fact]
    public async Task No_email_without_the_option_or_when_editing()
    {
        await InitAsync();

        var id = await SaveAsync(New(), null);
        var edit = (await _service.GetAsync(id))!;
        edit.Text = "Changed.";
        await SaveAsync(edit, new AnnouncementEmail());

        Assert.Empty(F.Emails.Sent);
        Assert.Null((await _service.GetAsync(id))!.EmailSentAt);
        Assert.DoesNotContain(await F.EventsAsync(), e => e.Type == EventTypes.Announcements.Sent);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3651)]
    public async Task Active_days_outside_the_range_are_rejected(int days)
    {
        await InitAsync();

        var result = await _service.SaveAsync(Admin, New(), new AnnouncementEmail(days));

        Assert.Contains(result.Errors, e => e is { Code: AnnouncementIssueCode.ActiveDaysInvalid, Field: AnnouncementFields.ActiveDays });
        Assert.Empty(F.Emails.Sent);
    }
}
