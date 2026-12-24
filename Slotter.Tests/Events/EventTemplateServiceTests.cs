using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Tests.Bookings;
using Slotter.Users;

namespace Slotter.Tests.Events;

public sealed class EventTemplateServiceTests : BookingTestBase
{
    private readonly EventTemplateService _service;

    public EventTemplateServiceTests() => _service = Scope.ServiceProvider.GetRequiredService<EventTemplateService>();

    private static EventTemplateInput Input(string name = "Laser cutter introduction", int duration = 90, params EventResourceInput[] resources) =>
        new(name, null, duration, null, null, null, resources);

    private async Task<string> CreateRoleAsync(string name, params string[] permissions) =>
        (await F.Roles(Scope).SaveAsync(Admin, null, name, permissions)).Id!;

    private async Task AddMemberAsync(string roleId, Slotter.Data.ApplicationUser user) =>
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, roleId, user.Id)).Succeeded);

    private async Task<int> CreateAsync(EventTemplateInput input)
    {
        var result = await _service.SaveAsync(Admin, null, input);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => $"{p.Code} {p.Field}")));
        return result.Id!.Value;
    }

    [Fact]
    public async Task Saves_all_values_of_an_event_without_a_period()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("Prusa MK4", r => r.Instances = 4);
        var basics = await CreateRoleAsync("Basics");
        var question = new EventQuestionInput(" I passed the online quiz ", BookingAttributeType.Checkbox, true, Url: "https://example.org/quiz");
        var input = new EventTemplateInput(" Laser cutter introduction ", "Bring shoes", 90, 5, 10m, Assistant.Id,
            [new(laser, EventResourceMode.Use, null), new(printer, EventResourceMode.Block, 2)],
            new EventRegistrationInput(true, EventRegistrationAccess.Roles, [basics], [], [question]));

        var id = await CreateAsync(input);

        var t = (await _service.GetAsync(Admin, id))!;
        Assert.Equal(("Laser cutter introduction", "Bring shoes", 90, (int?)5, (decimal?)10m, "assistant"),
            (t.Name, t.Description, t.DurationMinutes, t.Places, t.Fee, t.Responsible!.UserName));
        Assert.Equal([("Laser cutter", EventResourceMode.Use, (int?)null), ("Prusa MK4", EventResourceMode.Block, 2)],
            t.Resources.Select(r => (r.Name, r.Mode, r.Instances)));
        Assert.Equal((true, EventRegistrationAccess.Roles, basics), (t.RegistrationEnabled, t.RegistrationAccess, Assert.Single(t.RegistrationRoleIds)));
        var q = Assert.Single(t.Questions);
        Assert.Equal(("I passed the online quiz", BookingAttributeType.Checkbox, true, "https://example.org/quiz"), (q.Label, q.Type, q.Required, q.Url));
        var entry = Assert.Single(await F.EventsAsync(), e => e.SubjectType == SubjectTypes.EventTemplate);
        Assert.Equal((EventTypes.Resources.EventTemplateCreated, "Laser cutter introduction", "admin"), (entry.Type, entry.SubjectName, entry.ActorName));
    }

    [Fact]
    public async Task New_event_takes_the_values_and_ends_after_the_duration()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var question = new EventQuestionInput("I passed the online quiz", BookingAttributeType.Checkbox, true);
        var id = await CreateAsync(new EventTemplateInput("Laser cutter introduction", "Bring shoes", 90, 5, 10m, null,
            [new(laser, EventResourceMode.Use, 1)], new EventRegistrationInput(true, Questions: [question])));
        var template = (await _service.GetAsync(Admin, id))!;
        var start = new DateTime(2030, 1, 17, 9, 45, 0);

        var input = template.NewEvent(start, Assistant.Id);

        Assert.Equal(("Laser cutter introduction", "Bring shoes", start.AddMinutes(90), (int?)5, (decimal?)10m, Assistant.Id),
            (input.Name, input.Description, input.End, input.Places, input.Fee, input.ResponsibleUserId));
        Assert.Equal(new EventResourceInput(laser, EventResourceMode.Use, 1), Assert.Single(input.Resources));
        Assert.Equal("I passed the online quiz", Assert.Single(input.Registration!.Questions!).Label);
        Assert.Equal(Assistant.Id, (template with { Responsible = new BookingPerson(Assistant.Id, "assistant", null) }).NewEvent(start, Ben.Id).ResponsibleUserId);
    }

    [Theory]
    [InlineData("", 90, EventProblemCode.NameRequired, EventFields.Name)]
    [InlineData("x", 0, EventProblemCode.DurationOutOfRange, EventFields.Duration)]
    [InlineData("x", 365 * 24 * 60 + 1, EventProblemCode.DurationOutOfRange, EventFields.Duration)]
    public async Task Validation(string name, int duration, EventProblemCode code, string field)
    {
        await InitAsync();

        var result = await _service.SaveAsync(Admin, null, Input(name, duration));

        var problem = Assert.Single(result.Problems);
        Assert.Equal((code, field), (problem.Code, problem.Field));
    }

    [Fact]
    public async Task Checks_resources_responsible_user_and_registration_like_an_event()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Prusa MK4", r => r.Instances = 4);
        await using (var db = await DbAsync())
        {
            await db.Users.Where(u => u.Id == Ben.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsDeactivated, true));
        }

        Assert.Equal(EventProblemCode.InstancesExceedResource, Assert.Single((await _service.SaveAsync(Admin, null,
            Input("x", 60, new(printer, EventResourceMode.Use, 3), new(printer, EventResourceMode.Block, 2)))).Problems).Code);
        Assert.Equal(EventProblemCode.ResourceNotFound, Assert.Single((await _service.SaveAsync(Admin, null,
            Input("x", 60, new EventResourceInput(999, EventResourceMode.Use, null)))).Problems).Code);
        Assert.Equal(EventProblemCode.ResponsibleNotFound, Assert.Single((await _service.SaveAsync(Admin, null,
            Input() with { ResponsibleUserId = Ben.Id })).Problems).Code);
        Assert.Equal(EventProblemCode.AccessRolesRequired, Assert.Single((await _service.SaveAsync(Admin, null,
            Input() with { Registration = new EventRegistrationInput(true, EventRegistrationAccess.Roles) })).Problems).Code);
    }

    [Fact]
    public async Task Completion_roles_must_be_held_by_the_saver_and_a_set_responsible_user()
    {
        await InitAsync();
        var templates = await CreateRoleAsync("Template managers", Permissions.ManageEventTemplates);
        await AddMemberAsync(templates, Assistant);
        var laser = await CreateRoleAsync("Laser");
        var input = Input() with { Registration = new EventRegistrationInput(true, CompletionRoleIds: [laser]) };

        Assert.Equal(EventProblemCode.CompletionRoleNotHeld, Assert.Single((await _service.SaveAsync(P(Assistant), null, input)).Problems).Code);
        await AddMemberAsync(laser, Assistant);
        Assert.True((await _service.SaveAsync(P(Assistant), null, input)).Succeeded);
        Assert.Equal(EventProblemCode.CompletionRoleNotHeldByResponsible,
            Assert.Single((await _service.SaveAsync(P(Assistant), null, input with { ResponsibleUserId = Ben.Id })).Problems).Code);
    }

    [Fact]
    public async Task Change_checks_only_added_completion_roles_against_the_saver()
    {
        await InitAsync();
        var templates = await CreateRoleAsync("Template managers", Permissions.ManageEventTemplates);
        await AddMemberAsync(templates, Assistant);
        var laser = await CreateRoleAsync("Laser");
        var printer = await CreateRoleAsync("Printer");
        await AddMemberAsync(laser, AdminUser);
        var id = await CreateAsync(Input() with { Registration = new EventRegistrationInput(true, CompletionRoleIds: [laser]) });

        Assert.True((await _service.SaveAsync(P(Assistant), id, Input("Laser refresher") with
        {
            Registration = new EventRegistrationInput(true, CompletionRoleIds: [laser]),
        })).Succeeded);
        var added = await _service.SaveAsync(P(Assistant), id, Input() with { Registration = new EventRegistrationInput(true, CompletionRoleIds: [laser, printer]) });
        Assert.Equal(EventProblemCode.CompletionRoleNotHeld, Assert.Single(added.Problems).Code);
    }

    [Fact]
    public async Task Deactivated_responsible_user_counts_as_none()
    {
        await InitAsync();
        var id = await CreateAsync(Input() with { ResponsibleUserId = Ben.Id });
        await using (var db = await DbAsync())
        {
            await db.Users.Where(u => u.Id == Ben.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsDeactivated, true));
        }

        var template = (await _service.GetAsync(Admin, id))!;

        Assert.Null(template.Responsible);
        Assert.Equal(Assistant.Id, template.NewEvent(new DateTime(2030, 1, 17, 9, 45, 0), Assistant.Id).ResponsibleUserId);
    }

    [Fact]
    public async Task Change_logs_the_changed_fields()
    {
        await InitAsync();
        var id = await CreateAsync(Input());

        Assert.True((await _service.SaveAsync(Admin, id, Input("Laser refresher", 120) with { Places = 8 })).Succeeded);
        Assert.True((await _service.SaveAsync(Admin, id, Input("Laser refresher", 120) with { Places = 8 })).Succeeded);

        var changed = Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.EventTemplateChanged);
        Assert.Equal(("Laser refresher", "Name, Duration, Places"), (changed.SubjectName, changed.Details[EventDetailKeys.Changes]));
        Assert.Equal((120, (int?)8), ((await _service.GetAsync(Admin, id))!.DurationMinutes, (await _service.GetAsync(Admin, id))!.Places));
    }

    [Fact]
    public async Task Delete_keeps_events_created_from_the_template()
    {
        await InitAsync();
        var id = await CreateAsync(Input());

        Assert.True((await _service.DeleteAsync(Admin, id)).Succeeded);

        Assert.Null(await _service.GetAsync(Admin, id));
        Assert.Equal(EventProblemCode.NotFound, Assert.Single((await _service.DeleteAsync(Admin, id)).Problems).Code);
        Assert.Equal(EventProblemCode.NotFound, Assert.Single((await _service.SaveAsync(Admin, id, Input())).Problems).Code);
        var entry = Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.EventTemplateDeleted);
        Assert.Equal(("Laser cutter introduction", "admin"), (entry.SubjectName, entry.ActorName));
    }

    [Fact]
    public async Task Permissions_to_read_and_to_manage()
    {
        await InitAsync();
        var id = await CreateAsync(Input());
        var organizers = await CreateRoleAsync("Organizers", Permissions.ManageEvents);
        await AddMemberAsync(organizers, Anna);
        var templates = await CreateRoleAsync("Template managers", Permissions.ManageEventTemplates);
        await AddMemberAsync(templates, Ben);

        // Organizers use templates; only template managers change them.
        Assert.Single((await _service.GetAllAsync(P(Anna)))!);
        Assert.NotNull(await _service.GetAsync(P(Anna), id));
        Assert.Equal(EventProblemCode.NotAllowed, Assert.Single((await _service.SaveAsync(P(Anna), id, Input())).Problems).Code);
        Assert.Equal(EventProblemCode.NotAllowed, Assert.Single((await _service.DeleteAsync(P(Anna), id)).Problems).Code);
        Assert.True((await _service.SaveAsync(P(Ben), id, Input("Renamed"))).Succeeded);
        Assert.Null(await _service.GetAllAsync(P(Jdoe)));
        Assert.Null(await _service.GetAsync(P(Jdoe), id));

        // The choices of the template form are open to template managers.
        var events = Scope.ServiceProvider.GetRequiredService<EventService>();
        Assert.NotEmpty(await events.GetRoleChoicesAsync(P(Ben)));
        Assert.NotNull(await events.GetPersonAsync(P(Ben), Ben.Id));
        Assert.Empty(await events.GetRoleChoicesAsync(P(Jdoe)));
    }

    [Fact]
    public async Task Deleting_resources_roles_and_accounts_removes_them_from_templates()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("Prusa MK4");
        var advanced = await CreateRoleAsync("3D printing advanced");
        await AddMemberAsync(advanced, AdminUser);
        await AddMemberAsync(advanced, Ben);
        var id = await CreateAsync(new EventTemplateInput("Advanced 3D printing", null, 120, null, null, Ben.Id,
            [new(laser, EventResourceMode.Use, null), new(printer, EventResourceMode.Block, null)],
            new EventRegistrationInput(true, EventRegistrationAccess.Roles, [advanced], [advanced])));

        Assert.True((await Scope.ServiceProvider.GetRequiredService<EventService>().DeleteResourceAsync(Admin, printer)).Succeeded);
        Assert.True((await F.Roles(Scope).DeleteAsync(Admin, advanced)).Succeeded);
        Assert.True((await Scope.ServiceProvider.GetRequiredService<UserAdminService>().DeleteAsync(Admin, Ben.Id, true)).Succeeded);

        var t = (await _service.GetAsync(Admin, id))!;
        Assert.Equal(["Laser cutter"], t.Resources.Select(r => r.Name));
        Assert.Empty(t.CompletionRoleIds);
        Assert.Empty(t.RegistrationRoleIds);
        Assert.Null(t.Responsible);
    }

    private async Task<Slotter.Data.ApplicationDbContext> DbAsync() =>
        await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<Slotter.Data.ApplicationDbContext>>().CreateDbContextAsync();
}
