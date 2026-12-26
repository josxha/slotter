using System.Security.Claims;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Tests.Bookings;
using Slotter.Users;

namespace Slotter.Tests.Events;

public sealed class EventRegistrationServiceTests : BookingTestBase
{
    private readonly EventService _events;
    private readonly EventRegistrationService _service;

    public EventRegistrationServiceTests()
    {
        _events = Scope.ServiceProvider.GetRequiredService<EventService>();
        _service = Scope.ServiceProvider.GetRequiredService<EventRegistrationService>();
    }

    private static DateTime Tuesday => Monday.AddDays(1);

    private static readonly IReadOnlyDictionary<string, string?> NoAnswers = new Dictionary<string, string?>();

    private static EventInput Input(string name = "Laser cutter introduction", DateTime? start = null, int? places = null, decimal? fee = null,
        EventRegistrationInput? registration = null, string? responsible = null) =>
        new(name, "Bring safety glasses.", start ?? At(Tuesday, "13:00"), (start ?? At(Tuesday, "13:00")).AddHours(2), places, fee,
            responsible, [], registration ?? new EventRegistrationInput(true));

    private async Task<int> CreateAsync(EventInput input)
    {
        var result = await _events.SaveAsync(Admin, null, null, input with { ResponsibleUserId = input.ResponsibleUserId ?? Assistant.Id }, null);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Field}")));
        return result.Id!.Value;
    }

    private async Task<EventResult> ChangeAsync(int id, EventInput input) =>
        await _events.SaveAsync(Admin, id, (await _events.GetAsync(Admin, id))!.ChangedAt,
            input with { ResponsibleUserId = input.ResponsibleUserId ?? Assistant.Id }, null);

    private async Task RegisterAsync(Slotter.Data.ApplicationUser user, int id, IReadOnlyDictionary<string, string?>? answers = null,
        bool reminder = true)
    {
        var result = await _service.RegisterAsync(P(user), id, answers ?? NoAnswers, reminder);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    private async Task<Participant> ParticipantAsync(int id, Slotter.Data.ApplicationUser user) =>
        (await _service.GetPageAsync(Admin, id))!.Participants.Single(p => p.User?.UserName == user.UserName);

    private async Task<string> CreateRoleAsync(string name, params string[] permissions) =>
        (await F.Roles(Scope).SaveAsync(Admin, null, name, permissions)).Id!;

    private async Task AddMembersAsync(string roleId, params Slotter.Data.ApplicationUser[] users)
    {
        foreach (var user in users)
        {
            Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, roleId, user.Id)).Succeeded);
        }
    }

    [Fact]
    public async Task Anonymous_user_and_unknown_ids_are_refused()
    {
        await InitAsync();
        var id = await CreateAsync(Input());
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity());

        Assert.Empty(await _service.GetOverviewAsync(anonymous, new EventOverviewFilter()));
        Assert.Null(await _service.GetPageAsync(anonymous, id));
        Assert.Empty(await _service.GetMineAsync(anonymous, true));
        Assert.Equal(RegistrationProblemCode.NotAllowed, Assert.Single((await _service.RegisterAsync(anonymous, id, NoAnswers, true)).Problems).Code);
        Assert.Equal(RegistrationProblemCode.NotAllowed, Assert.Single((await _service.CancelOwnAsync(anonymous, id)).Problems).Code);
        Assert.Equal(RegistrationProblemCode.NotFound, Assert.Single((await _service.RegisterAsync(P(Jdoe), 999, NoAnswers, true)).Problems).Code);
        Assert.Equal(RegistrationProblemCode.NotFound, Assert.Single((await _service.SetPaidAsync(Admin, 999, true)).Problems).Code);
    }

    [Fact]
    public async Task Overview_search_matches_name_and_description()
    {
        await InitAsync();
        await CreateAsync(Input("Laser cutter introduction"));
        await CreateAsync(Input("Soldering basics") with { Description = null });

        Assert.Equal(["Laser cutter introduction"], (await _service.GetOverviewAsync(P(Jdoe), new EventOverviewFilter(Search: "safety"))).Select(e => e.Name));
        Assert.Equal(["Soldering basics"], (await _service.GetOverviewAsync(P(Jdoe), new EventOverviewFilter(Search: "SOLDER"))).Select(e => e.Name));
    }

    [Fact]
    public async Task Register_confirms_notifies_and_logs()
    {
        await InitAsync();
        var id = await CreateAsync(Input(places: 2, fee: 12.5m));
        F.Emails.Sent.Clear();

        await RegisterAsync(Jdoe, id);

        Assert.Equal([(EmailTypes.EventRegistered, "jdoe@example.org"), (EmailTypes.EventRegistrationNotice, "assistant@example.org")],
            F.Emails.Sent.Select(m => (m.Type, m.To.Address)));
        Assert.Contains("Laser cutter introduction", F.Emails.Sent[0].Subject);
        Assert.Contains("12.50", F.Emails.Sent[0].TextBody);
        Assert.Contains("Bring safety glasses.", F.Emails.Sent[0].TextBody);
        Assert.Contains($"https://slotter.example.org/events/{id}", F.Emails.Sent[0].TextBody);
        var entry = Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.RegistrationCreated);
        Assert.Equal((SubjectTypes.Event, "Laser cutter introduction", "jdoe"), (entry.SubjectType, entry.SubjectName, entry.ActorName));

        var page = (await _service.GetPageAsync(P(Jdoe), id))!;
        Assert.Equal((EventRegistrationStatus.Registered, (decimal?)12.5m, true, 1, (RegistrationProblemCode?)RegistrationProblemCode.AlreadyRegistered),
            (page.Own!.Status, page.Own.Fee, page.CanCancelOwn, page.FreePlaces, page.RegisterProblem));
        Assert.False(page.CanManage);
        Assert.Empty(page.Participants);
        var overview = Assert.Single(await _service.GetOverviewAsync(P(Jdoe), new EventOverviewFilter()));
        Assert.Equal((id, (int?)1, (EventRegistrationStatus?)EventRegistrationStatus.Registered), (overview.Id, overview.FreePlaces, overview.Registration));
        Assert.Equal(["Laser cutter introduction"], (await _service.GetMineAsync(P(Jdoe), false)).Select(r => r.Name));
    }

    [Fact]
    public async Task User_without_roles_registers_and_the_notice_names_them()
    {
        await InitAsync();
        var max = await F.CreateUserAsync("max", "Max", "Muster", "max@example.org");
        var id = await CreateAsync(Input(places: 5));
        F.Emails.Sent.Clear();

        await RegisterAsync(max, id);

        var notice = F.Emails.Sent.Single(m => m.Type == EmailTypes.EventRegistrationNotice);
        Assert.Contains("Max Muster", notice.TextBody);
        Assert.Contains("4", notice.TextBody);
    }

    [Fact]
    public async Task No_notice_when_the_responsible_user_registers()
    {
        await InitAsync();
        var id = await CreateAsync(Input(responsible: Jdoe.Id));
        F.Emails.Sent.Clear();

        await RegisterAsync(Jdoe, id);

        Assert.Equal([EmailTypes.EventRegistered], F.Emails.Sent.Select(m => m.Type));
    }

    [Fact]
    public async Task Fee_is_kept_when_the_event_fee_changes()
    {
        await InitAsync();
        var id = await CreateAsync(Input(fee: 10m));
        await RegisterAsync(Jdoe, id);

        Assert.True((await ChangeAsync(id, Input(fee: 20m))).Succeeded);
        await RegisterAsync(Anna, id);

        Assert.Equal((10m, 20m), ((await ParticipantAsync(id, Jdoe)).Fee, (await ParticipantAsync(id, Anna)).Fee));
    }

    [Fact]
    public async Task No_places_left_closed_and_not_open()
    {
        await InitAsync();
        var id = await CreateAsync(Input(places: 1));
        await RegisterAsync(Jdoe, id);

        Assert.Equal([RegistrationProblemCode.NoPlacesLeft], (await _service.RegisterAsync(P(Anna), id, NoAnswers, true)).Problems.Select(p => p.Code));
        Assert.Equal(RegistrationProblemCode.NoPlacesLeft, (await _service.GetPageAsync(P(Anna), id))!.RegisterProblem);

        var off = await CreateAsync(Input("Workshop", registration: EventRegistrationInput.Off));
        Assert.Null(await _service.GetPageAsync(P(Anna), off));
        Assert.Equal([RegistrationProblemCode.NotFound], (await _service.RegisterAsync(P(Anna), off, NoAnswers, true)).Problems.Select(p => p.Code));

        F.Time.SetLocal(At(Tuesday, "13:00"));
        var page = (await _service.GetPageAsync(P(Ben), id))!;
        Assert.Equal((RegistrationProblemCode.Closed, true), (page.RegisterProblem, page.HasStarted));
        Assert.Equal([RegistrationProblemCode.Closed], (await _service.RegisterAsync(P(Ben), id, NoAnswers, true)).Problems.Select(p => p.Code));
    }

    [Fact]
    public async Task Access_restricted_to_roles()
    {
        await InitAsync();
        var id = await CreateAsync(Input(registration: new EventRegistrationInput(true, EventRegistrationAccess.Roles, [StaffRole])));

        Assert.Null(await _service.GetPageAsync(P(Jdoe), id));
        Assert.Empty(await _service.GetOverviewAsync(P(Jdoe), new EventOverviewFilter()));
        Assert.Equal([RegistrationProblemCode.NotFound], (await _service.RegisterAsync(P(Jdoe), id, NoAnswers, true)).Problems.Select(p => p.Code));
        await RegisterAsync(Assistant, id);
        await RegisterAsync(AdminUser, id);

        var organizers = await CreateRoleAsync("Organizers", Permissions.ManageEvents);
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, organizers, Ben.Id)).Succeeded);
        var page = (await _service.GetPageAsync(P(Ben), id))!;
        Assert.Equal((true, (RegistrationProblemCode?)RegistrationProblemCode.NoAccess, 2), (page.CanManage, page.RegisterProblem, page.Participants.Count));
        Assert.Empty(await _service.GetOverviewAsync(P(Ben), new EventOverviewFilter()));
    }

    [Fact]
    public async Task Access_restricted_to_signed_in_users_role_admits_everyone_signed_in()
    {
        await InitAsync();
        var id = await CreateAsync(Input(registration: new EventRegistrationInput(true, EventRegistrationAccess.Roles, [BuiltInRoles.SignedInUsersId])));

        Assert.NotNull(await _service.GetPageAsync(P(Jdoe), id));
        await RegisterAsync(Jdoe, id);
    }

    [Fact]
    public async Task Answers_are_checked_and_stored_with_their_labels()
    {
        await InitAsync();
        var id = await CreateAsync(Input(registration: new EventRegistrationInput(true, Questions:
        [
            new EventQuestionInput("Online test done", BookingAttributeType.Checkbox, true, Url: "https://example.org/test"),
            new EventQuestionInput("Experience", BookingAttributeType.Select, false, Choices: ["None", "Some"]),
            new EventQuestionInput("Comment", BookingAttributeType.Text, false, MaxLength: 5),
        ])));

        var failed = await _service.RegisterAsync(P(Jdoe), id, new Dictionary<string, string?> { ["q3"] = "too long" }, true);
        Assert.Equal([("Attribute:q1", RegistrationProblemCode.Answer), ("Attribute:q3", RegistrationProblemCode.Answer)], failed.Problems.Select(p => (p.Field, p.Code)));

        await RegisterAsync(Jdoe, id, new Dictionary<string, string?> { ["q1"] = "true", ["q2"] = "Some" });
        Assert.True((await ChangeAsync(id, Input(registration: new EventRegistrationInput(true)))).Succeeded);

        Assert.Equal([new EventAnswer("Online test done", BookingAttributeType.Checkbox, "true"), new EventAnswer("Experience", BookingAttributeType.Select, "Some")],
            (await ParticipantAsync(id, Jdoe)).Answers);
    }

    [Fact]
    public async Task Cancel_own_until_the_start_and_register_again()
    {
        await InitAsync();
        var id = await CreateAsync(Input(places: 1, fee: 5m));
        await RegisterAsync(Jdoe, id);
        F.Emails.Sent.Clear();

        Assert.True((await _service.CancelOwnAsync(P(Jdoe), id)).Succeeded);

        Assert.Equal([(EmailTypes.EventRegistrationCancelledNotice, "assistant@example.org")], F.Emails.Sent.Select(m => (m.Type, m.To.Address)));
        Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.RegistrationCancelled);
        Assert.Empty(await _service.GetMineAsync(P(Jdoe), false));
        Assert.Equal(EventRegistrationStatus.Cancelled, Assert.Single(await _service.GetMineAsync(P(Jdoe), true)).Status);
        await RegisterAsync(Anna, id);
        Assert.Equal([RegistrationProblemCode.NoPlacesLeft], (await _service.RegisterAsync(P(Jdoe), id, NoAnswers, true)).Problems.Select(p => p.Code));
        Assert.True((await _service.CancelOwnAsync(P(Anna), id)).Succeeded);

        await RegisterAsync(Jdoe, id, reminder: false);
        var again = await ParticipantAsync(id, Jdoe);
        Assert.Equal((EventRegistrationStatus.Registered, (string?)null, (BookingPerson?)null), (again.Status, again.CancellationReason, again.CancelledBy));
        await using (var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<Slotter.Data.ApplicationDbContext>>().CreateDbContextAsync())
        {
            Assert.Equal(2, await db.EventRegistrations.CountAsync());
        }

        F.Time.SetLocal(At(Tuesday, "13:00"));
        Assert.Equal([RegistrationProblemCode.Closed], (await _service.CancelOwnAsync(P(Jdoe), id)).Problems.Select(p => p.Code));
        Assert.Equal([RegistrationProblemCode.NotRegistered], (await _service.CancelOwnAsync(P(Ben), id)).Problems.Select(p => p.Code));
    }

    [Fact]
    public async Task Emails_use_the_language_of_each_recipient()
    {
        await InitAsync();
        await PreferAsync(Assistant, "en");
        var id = await CreateAsync(Input());
        F.Emails.Sent.Clear();

        await InCultureAsync("de", () => RegisterAsync(Jdoe, id));
        var jdoe = await ParticipantAsync(id, Jdoe);
        Assert.True((await InCultureAsync("en", () => _service.RemoveAsync(Admin, jdoe.RegistrationId, null))).Succeeded);

        Assert.Equal([(EmailTypes.EventRegistered, "Angemeldet: Laser cutter introduction"),
                (EmailTypes.EventRegistrationNotice, "New registration: Laser cutter introduction"),
                (EmailTypes.EventRegistrationRemoved, "Anmeldung storniert: Laser cutter introduction")],
            F.Emails.Sent.Select(m => (m.Type, m.Subject)));
    }

    [Fact]
    public async Task Managers_remove_participants_until_the_end()
    {
        await InitAsync();
        var id = await CreateAsync(Input());
        await RegisterAsync(Jdoe, id);
        await RegisterAsync(Anna, id);
        var jdoe = await ParticipantAsync(id, Jdoe);
        F.Emails.Sent.Clear();

        Assert.Equal([RegistrationProblemCode.NotAllowed], (await _service.RemoveAsync(P(Anna), jdoe.RegistrationId, null)).Problems.Select(p => p.Code));
        Assert.Equal([RegistrationProblemCode.ReasonTooLong],
            (await _service.RemoveAsync(Admin, jdoe.RegistrationId, new string('x', EventRegistration.ReasonMaxLength + 1))).Problems.Select(p => p.Code));
        F.Time.SetLocal(At(Tuesday, "14:00"));
        Assert.True((await _service.RemoveAsync(Admin, jdoe.RegistrationId, "Online test missing")).Succeeded);

        var removed = await ParticipantAsync(id, Jdoe);
        Assert.Equal((EventRegistrationStatus.Cancelled, "Online test missing", "admin"), (removed.Status, removed.CancellationReason, removed.CancelledBy!.UserName));
        var mail = Assert.Single(F.Emails.Sent);
        Assert.Equal((EmailTypes.EventRegistrationRemoved, "jdoe@example.org"), (mail.Type, mail.To.Address));
        Assert.Contains("Online test missing", mail.TextBody);
        Assert.Equal("Online test missing", Assert.Single(await _service.GetMineAsync(P(Jdoe), true)).CancellationReason);

        F.Time.SetLocal(At(Tuesday, "15:00"));
        Assert.Equal([RegistrationProblemCode.Ended],
            (await _service.RemoveAsync(Admin, (await ParticipantAsync(id, Anna)).RegistrationId, null)).Problems.Select(p => p.Code));
    }

    [Fact]
    public async Task Paid_mark_only_with_a_fee()
    {
        await InitAsync();
        var paid = await CreateAsync(Input(fee: 5m));
        var free = await CreateAsync(Input("Free introduction"));
        await RegisterAsync(Jdoe, paid);
        await RegisterAsync(Jdoe, free);

        var registration = (await ParticipantAsync(paid, Jdoe)).RegistrationId;
        Assert.True((await _service.SetPaidAsync(Admin, registration, true)).Succeeded);
        Assert.NotNull((await ParticipantAsync(paid, Jdoe)).PaidAt);
        Assert.True((await _service.SetPaidAsync(Admin, registration, false)).Succeeded);
        Assert.Null((await ParticipantAsync(paid, Jdoe)).PaidAt);
        Assert.Equal([RegistrationProblemCode.NoFee],
            (await _service.SetPaidAsync(Admin, (await ParticipantAsync(free, Jdoe)).RegistrationId, true)).Problems.Select(p => p.Code));
        Assert.Equal([RegistrationProblemCode.NotAllowed], (await _service.SetPaidAsync(P(Jdoe), registration, true)).Problems.Select(p => p.Code));

        // Registering again replaces the paid mark.
        Assert.True((await _service.SetPaidAsync(Admin, registration, true)).Succeeded);
        Assert.True((await _service.CancelOwnAsync(P(Jdoe), paid)).Succeeded);
        await RegisterAsync(Jdoe, paid);
        Assert.Null((await ParticipantAsync(paid, Jdoe)).PaidAt);
    }

    [Fact]
    public async Task Completion_adds_the_role_once_and_removing_the_mark_keeps_it()
    {
        await InitAsync();
        var laserUsers = await CreateRoleAsync("Laser cutter users", Permissions.BookResources);
        await AddMembersAsync(laserUsers, AdminUser, Assistant);
        var id = await CreateAsync(Input(registration: new EventRegistrationInput(true, CompletionRoleIds: [laserUsers])));
        await RegisterAsync(Jdoe, id);
        var registration = (await ParticipantAsync(id, Jdoe)).RegistrationId;

        Assert.Equal([RegistrationProblemCode.NotStarted], (await _service.SetCompletedAsync(Admin, registration, true)).Problems.Select(p => p.Code));
        F.Time.SetLocal(At(Tuesday, "13:30"));
        Assert.True((await _service.SetCompletedAsync(Admin, registration, true)).Succeeded);

        Assert.NotNull((await ParticipantAsync(id, Jdoe)).CompletedAt);
        Assert.True(await F.IsInRoleAsync(Jdoe, "Laser cutter users"));
        Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.ParticipantCompleted);
        bool AddedLaser(Slotter.EventLog.EventLogEntry e) => e.Type == EventTypes.Roles.MemberAdded && e.SubjectName == "jdoe"
            && e.Details.GetValueOrDefault(EventDetailKeys.Role) == "Laser cutter users";
        var added = Assert.Single(await F.EventsAsync(), AddedLaser);
        Assert.Equal("admin", added.ActorName);

        Assert.True((await _service.SetCompletedAsync(Admin, registration, false)).Succeeded);
        Assert.Null((await ParticipantAsync(id, Jdoe)).CompletedAt);
        Assert.True(await F.IsInRoleAsync(Jdoe, "Laser cutter users"));
        Assert.True((await _service.SetCompletedAsync(Admin, registration, true)).Succeeded);
        Assert.Single(await F.EventsAsync(), AddedLaser);

        F.Time.SetLocal(At(Tuesday, "16:00").AddDays(14));
        Assert.True((await _service.SetCompletedAsync(Admin, registration, false)).Succeeded);
    }

    [Fact]
    public async Task Completion_grants_every_missing_role_without_checking_the_actor()
    {
        await InitAsync();
        var organizers = await CreateRoleAsync("Organizers", Permissions.ManageEvents, Permissions.BookResources);
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, organizers, Ben.Id)).Succeeded);
        var basics = await CreateRoleAsync("Workshop basics");
        await AddMembersAsync(basics, AdminUser, Assistant, Jdoe);
        await AddMembersAsync(StaffRole, AdminUser);
        var id = await CreateAsync(Input("Workshop introduction", registration: new EventRegistrationInput(true, CompletionRoleIds: [basics, StaffRole])));
        Assert.Equal(new[] { basics, StaffRole }.Order(StringComparer.Ordinal), (await _events.GetAsync(Admin, id))!.CompletionRoleIds);
        await RegisterAsync(Jdoe, id);
        F.Time.SetLocal(At(Tuesday, "13:30"));

        // Ben holds neither role nor the permissions of "Staff".
        Assert.True((await _service.SetCompletedAsync(P(Ben), (await ParticipantAsync(id, Jdoe)).RegistrationId, true)).Succeeded);

        Assert.True(await F.IsInRoleAsync(Jdoe, "Workshop basics"));
        Assert.True(await F.IsInRoleAsync(Jdoe, "Staff"));
        var jdoeAdded = (await F.EventsAsync()).Where(e => e.Type == EventTypes.Roles.MemberAdded && e.SubjectName == "jdoe").ToList();
        Assert.Equal("ben", Assert.Single(jdoeAdded, e => e.Details[EventDetailKeys.Role] == "Staff").ActorName);
        Assert.Single(jdoeAdded, e => e.Details[EventDetailKeys.Role] == "Workshop basics");
    }

    [Fact]
    public async Task Completion_roles_must_be_held_by_the_actor_and_the_responsible_user()
    {
        await InitAsync();
        var organizers = await CreateRoleAsync("Organizers", Permissions.ManageEvents, Permissions.BookResources);
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, organizers, Ben.Id)).Succeeded);
        var laser = await CreateRoleAsync("Laser");
        var input = Input() with { ResponsibleUserId = Ben.Id };

        async Task<IEnumerable<EventProblemCode>> ProblemsAsync(params string[] roleIds) =>
            (await _events.SaveAsync(P(Ben), null, null, input with { Registration = new EventRegistrationInput(true, CompletionRoleIds: roleIds) }, null))
            .Problems.Select(p => p.Code);

        // Equal permissions through other roles do not count: "Laser" has none, Ben is no member.
        Assert.Equal([EventProblemCode.CompletionRoleNotHeld], await ProblemsAsync(laser));
        Assert.Equal([EventProblemCode.CompletionRoleNotHeld], await ProblemsAsync(StaffRole));
        Assert.Equal([EventProblemCode.CompletionRoleBuiltIn], await ProblemsAsync(await F.AdministratorRoleIdAsync()));
        Assert.Equal([EventProblemCode.CompletionRoleBuiltIn], await ProblemsAsync(BuiltInRoles.SignedInUsersId));
        Assert.Equal([EventProblemCode.RoleNotFound], await ProblemsAsync(laser, "missing"));
        await AddMembersAsync(laser, Ben);
        Assert.Empty(await ProblemsAsync(laser, " ", laser));

        // The responsible user must hold every completion role too.
        await AddMembersAsync(laser, AdminUser);
        var id = await CreateAsync(Input(registration: new EventRegistrationInput(true, CompletionRoleIds: [laser]), responsible: Ben.Id));
        var result = await _events.SaveAsync(Admin, null, null, Input(registration: new EventRegistrationInput(true, CompletionRoleIds: [laser]))
            with { ResponsibleUserId = Anna.Id }, null);
        Assert.Equal([EventProblemCode.CompletionRoleNotHeldByResponsible], result.Problems.Select(p => p.Code));
        Assert.Equal([EventFields.CompletionRole], result.Problems.Select(p => p.Field));

        // Roles the event has are checked again only against a new responsible user.
        Assert.True((await F.Roles(Scope).RemoveMemberAsync(Admin, laser, Ben.Id)).Succeeded);
        Assert.True((await F.Roles(Scope).RemoveMemberAsync(Admin, laser, AdminUser.Id)).Succeeded);
        var same = Input("Renamed", registration: new EventRegistrationInput(true, CompletionRoleIds: [laser]), responsible: Ben.Id);
        Assert.True((await ChangeAsync(id, same)).Succeeded);
        Assert.Equal([EventProblemCode.CompletionRoleNotHeldByResponsible],
            (await ChangeAsync(id, same with { ResponsibleUserId = Anna.Id })).Problems.Select(p => p.Code));
    }

    [Fact]
    public async Task Registration_settings_are_validated()
    {
        await InitAsync();
        var tooMany = Enumerable.Range(0, EventQuestion.MaxCount + 1).Select(i => new EventQuestionInput($"Q{i}", BookingAttributeType.Checkbox, false)).ToList();

        Assert.Equal([EventProblemCode.AccessRolesRequired], EventService.ValidateRegistration(new(true, EventRegistrationAccess.Roles)).Select(p => p.Code));
        Assert.Equal([EventProblemCode.TooManyQuestions], EventService.ValidateRegistration(new(true, Questions: tooMany)).Select(p => p.Code));
        Assert.Empty(EventService.ValidateRegistration(new(false, EventRegistrationAccess.Roles, Questions: tooMany)));
        Assert.Equal(
            [(EventProblemCode.QuestionLabelRequired, "Question0"), (EventProblemCode.QuestionMaxLengthOutOfRange, "Question1"),
                (EventProblemCode.QuestionChoicesInvalid, "Question2"), (EventProblemCode.QuestionUrlInvalid, "Question3"),
                (EventProblemCode.QuestionChoicesInvalid, "Question4")],
            EventService.ValidateRegistration(new(true, Questions:
            [
                new(" ", BookingAttributeType.Checkbox, false),
                new("Text", BookingAttributeType.Text, false, MaxLength: 0),
                new("Choice", BookingAttributeType.Select, false, Choices: ["A", "A"]),
                new("Link", BookingAttributeType.Checkbox, false, Url: "ftp://example.org"),
                new("Parts", BookingAttributeType.Checklist, false, Choices: ["Body"]),
            ])).Select(p => (p.Code, p.Field)));
        Assert.Equal([EventProblemCode.RoleNotFound],
            (await _events.SaveAsync(Admin, null, null, Input(registration: new(true, EventRegistrationAccess.Roles, ["missing"])) with { ResponsibleUserId = Assistant.Id }, null))
            .Problems.Select(p => p.Code));
    }

    [Fact]
    public async Task Places_not_below_registrations_and_registration_not_turned_off_with_participants()
    {
        await InitAsync();
        var id = await CreateAsync(Input(places: 3));
        await RegisterAsync(Jdoe, id);
        await RegisterAsync(Anna, id);

        Assert.Equal([EventProblemCode.PlacesBelowRegistrations], (await ChangeAsync(id, Input(places: 1))).Problems.Select(p => p.Code));
        Assert.Equal([EventProblemCode.RegistrationsExist], (await ChangeAsync(id, Input(registration: EventRegistrationInput.Off))).Problems.Select(p => p.Code));
        Assert.True((await ChangeAsync(id, Input(places: 2))).Succeeded);
    }

    [Fact]
    public async Task Event_cancelled_cancels_registrations_with_the_reason()
    {
        await InitAsync();
        var id = await CreateAsync(Input());
        await RegisterAsync(Jdoe, id);
        await RegisterAsync(Anna, id);
        Assert.True((await _service.CancelOwnAsync(P(Anna), id)).Succeeded);
        F.Emails.Sent.Clear();

        Assert.True((await _events.CancelAsync(Admin, id, (await _events.GetAsync(Admin, id))!.ChangedAt, "Trainer ill")).Succeeded);

        var mail = Assert.Single(F.Emails.Sent, m => m.Type == EmailTypes.EventRegistrationEventCancelled);
        Assert.Equal("jdoe@example.org", mail.To.Address);
        Assert.Contains("Trainer ill", mail.TextBody);
        Assert.Equal((EventRegistrationStatus.Cancelled, "Trainer ill"), ((await ParticipantAsync(id, Jdoe)).Status, (await ParticipantAsync(id, Jdoe)).CancellationReason));
        var mine = Assert.Single(await _service.GetMineAsync(P(Jdoe), true));
        Assert.Equal("Trainer ill", mine.CancellationReason);
        Assert.Equal("Trainer ill", Assert.Single(await _service.GetMineAsync(P(Anna), true)).CancellationReason);
        Assert.NotNull(await _service.GetPageAsync(P(Jdoe), id));
        Assert.Null(await _service.GetPageAsync(P(Ben), id));

        Assert.True((await _events.DeleteAsync(Admin, id)).Succeeded);
        Assert.Empty(await _service.GetMineAsync(P(Jdoe), true));
    }

    [Fact]
    public async Task Event_moved_notifies_participants_and_schedules_the_reminder_again()
    {
        await InitAsync();
        var reminders = F.Services.GetRequiredService<BookingReminderService>();
        var id = await CreateAsync(Input());
        await RegisterAsync(Jdoe, id);
        await RegisterAsync(Anna, id, reminder: false);
        F.Time.SetLocal(At(Monday, "13:00"));
        Assert.Equal(1, await reminders.SendDueAsync());
        Assert.Equal((EmailTypes.EventReminder, "jdoe@example.org"), (F.Emails.Sent[^1].Type, F.Emails.Sent[^1].To.Address));
        Assert.Equal(0, await reminders.SendDueAsync());
        F.Emails.Sent.Clear();

        Assert.True((await ChangeAsync(id, Input(start: At(Tuesday, "15:00")))).Succeeded);

        Assert.Equal(["anna@example.org", "jdoe@example.org"], F.Emails.Sent.Where(m => m.Type == EmailTypes.EventMoved).Select(m => m.To.Address).Order());
        Assert.Contains("Previous period: Tuesday, January 5, 2027, 1:00", F.Emails.Sent.First(m => m.Type == EmailTypes.EventMoved).TextBody); // registration language
        // The reminder is due again one lead time before the new start.
        F.Time.SetLocal(At(Monday, "14:59"));
        Assert.Equal(0, await reminders.SendDueAsync());
        F.Time.SetLocal(At(Monday, "15:00"));
        Assert.Equal(1, await reminders.SendDueAsync());
        Assert.Equal((EmailTypes.EventReminder, "jdoe@example.org"), (F.Emails.Sent[^1].Type, F.Emails.Sent[^1].To.Address));
    }

    [Fact]
    public async Task Registration_reminder_in_the_registration_language()
    {
        await InitAsync();
        var reminders = F.Services.GetRequiredService<BookingReminderService>();
        var id = await CreateAsync(Input(fee: 5m));
        var ui = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("de");
            await RegisterAsync(Jdoe, id);
        }
        finally
        {
            CultureInfo.CurrentUICulture = ui;
        }

        F.Emails.Sent.Clear();
        F.Time.SetLocal(At(Monday, "12:59"));
        Assert.Equal(0, await reminders.SendDueAsync());
        F.Time.SetLocal(At(Monday, "13:00"));
        Assert.Equal(1, await reminders.SendDueAsync());

        var mail = Assert.Single(F.Emails.Sent);
        Assert.Equal(EmailTypes.EventReminder, mail.Type);
        Assert.Contains("Erinnerung", mail.Subject);
        Assert.Contains("5,00", mail.TextBody);
    }

    [Fact]
    public async Task Deleting_the_participant_account_deletes_the_registration()
    {
        await InitAsync();
        var id = await CreateAsync(Input(places: 1));
        await RegisterAsync(Ben, id);

        Assert.True((await Scope.ServiceProvider.GetRequiredService<UserAdminService>().DeleteAsync(Admin, Ben.Id, true)).Succeeded);

        Assert.Empty((await _service.GetPageAsync(Admin, id))!.Participants);
        await RegisterAsync(Jdoe, id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Deleting_the_participant_account_after_the_start_keeps_or_deletes_the_registration(bool deleteOwnedData)
    {
        await InitAsync();
        var id = await CreateAsync(Input(places: 5, registration: new EventRegistrationInput(true,
            Questions: [new EventQuestionInput("Material", BookingAttributeType.Text, true)])));
        await RegisterAsync(Ben, id, new Dictionary<string, string?> { ["q1"] = "PLA" });
        F.Time.SetLocal(At(Tuesday, "16:00"));
        Assert.True((await _service.SetCompletedAsync(Admin, (await ParticipantAsync(id, Ben)).RegistrationId, true)).Succeeded);

        Assert.True((await Scope.ServiceProvider.GetRequiredService<UserAdminService>().DeleteAsync(Admin, Ben.Id, deleteOwnedData)).Succeeded);

        var participants = (await _service.GetPageAsync(Admin, id))!.Participants;
        if (deleteOwnedData)
        {
            Assert.Empty(participants);
        }
        else
        {
            var kept = Assert.Single(participants);
            Assert.Equal((null, true), (kept.User, kept.CompletedAt is not null));
            Assert.Empty(kept.Answers);
        }
    }

    [Fact]
    public async Task Overview_filters_by_period_and_search()
    {
        await InitAsync();
        await CreateAsync(Input("Laser cutter introduction"));
        await CreateAsync(Input("3D printing workshop", start: At(Monday.AddDays(8), "13:00")));
        await CreateAsync(Input("Internal", registration: EventRegistrationInput.Off));

        async Task<IEnumerable<string>> NamesAsync(EventOverviewFilter filter) =>
            (await _service.GetOverviewAsync(P(Jdoe), filter)).Select(e => e.Name);

        Assert.Equal(["Laser cutter introduction", "3D printing workshop"], await NamesAsync(new()));
        Assert.Equal(["Laser cutter introduction"], await NamesAsync(new(To: DateOnly.FromDateTime(Tuesday))));
        Assert.Equal(["3D printing workshop"], await NamesAsync(new(From: DateOnly.FromDateTime(Monday.AddDays(8)))));
        Assert.Equal(["Laser cutter introduction"], await NamesAsync(new(Search: "LASER")));
        Assert.Equal(2, (await NamesAsync(new(Search: "glasses"))).Count());
        Assert.Empty(await NamesAsync(new(Search: "missing")));

        F.Time.SetLocal(At(Tuesday, "15:00"));
        Assert.Equal(["3D printing workshop"], await NamesAsync(new()));
    }

    [Fact]
    public async Task Role_used_by_an_upcoming_event_cannot_be_deleted()
    {
        await InitAsync();
        var trainees = await CreateRoleAsync("Trainees", Permissions.BookResources);
        var graduates = await CreateRoleAsync("Graduates", Permissions.BookResources);
        await AddMembersAsync(graduates, AdminUser, Assistant);
        var id = await CreateAsync(Input(registration: new EventRegistrationInput(true, EventRegistrationAccess.Roles, [trainees], [graduates])));

        foreach (var role in new[] { trainees, graduates })
        {
            var result = await F.Roles(Scope).DeleteAsync(Admin, role);
            Assert.Equal(RoleIssueCodes.RoleUsedByResource, Assert.Single(result.Errors));
            Assert.Contains("Laser cutter introduction", result.Detail);
        }

        F.Time.SetLocal(At(Tuesday, "15:00"));
        Assert.True((await F.Roles(Scope).DeleteAsync(Admin, graduates)).Succeeded);
        Assert.Empty((await _events.GetAsync(Admin, id))!.CompletionRoleIds);
    }

    [Fact]
    public async Task Calendar_links_event_entries_for_users_who_may_view_the_event()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var open = await CreateAsync(Input() with { Resources = [new(laser, EventResourceMode.Use, null)] });
        var restricted = await CreateAsync(Input("Staff training", start: At(Tuesday, "16:00")) with
        {
            Resources = [new(laser, EventResourceMode.Block, null)],
            Registration = new EventRegistrationInput(true, EventRegistrationAccess.Roles, [StaffRole]),
        });
        var calendar = Scope.ServiceProvider.GetRequiredService<BookingCalendarService>();

        async Task<IEnumerable<int?>> LinksAsync(Slotter.Data.ApplicationUser viewer) =>
            (await calendar.GetDayAsync(P(viewer), Tuesday, []))
            .Resources.Single(r => r.Id == laser).Rows.SelectMany(r => r).Select(e => e.EventId);

        // Blocked entries come first within a row.
        Assert.Equal([null, open], await LinksAsync(Jdoe));
        Assert.Equal([restricted, open], await LinksAsync(Assistant));
    }

    /// <summary>Two parallel registrations for the last place, each with its own connection.</summary>
    [Fact]
    public async Task Concurrent_registrations_for_the_last_place()
    {
        using var test = new EventRegistrationServiceTests();
        await test.InitAsync();
        var id = await test.CreateAsync(Input(places: 1));

        var results = await Task.WhenAll(new[] { test.Jdoe, test.Anna }.Select(user => Task.Run(async () =>
        {
            using var scope = test.F.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<EventRegistrationService>().RegisterAsync(P(user), id, NoAnswers, true);
        })));

        Assert.Single(results, r => r.Succeeded);
        Assert.Equal([RegistrationProblemCode.NoPlacesLeft], results.Single(r => !r.Succeeded).Problems.Select(p => p.Code));
    }

    [Fact]
    public async Task Responsible_user_views_the_event_and_sees_own_events_in_the_period()
    {
        await InitAsync();
        var staff = await CreateAsync(Input("Staff meeting", registration: EventRegistrationInput.Off, responsible: Jdoe.Id));
        await CreateAsync(Input("Later", start: At(Monday.AddDays(30), "13:00"), registration: EventRegistrationInput.Off, responsible: Jdoe.Id));
        await CreateAsync(Input("Other", registration: EventRegistrationInput.Off));

        Assert.Equal("Staff meeting", (await _service.GetPageAsync(P(Jdoe), staff))!.Name);
        Assert.Null(await _service.GetPageAsync(P(Anna), staff));
        Assert.Equal([staff], await _service.ViewableAsync(Jdoe.Id, [staff]));
        Assert.Equal(["Staff meeting"], (await _service.GetResponsibleAsync(P(Jdoe), Monday.AddDays(28))).Select(e => e.Name));
        Assert.Empty(await _service.GetResponsibleAsync(new System.Security.Claims.ClaimsPrincipal(), Monday.AddDays(28)));
    }
}
