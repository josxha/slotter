using Microsoft.Extensions.DependencyInjection;
using Slotter.Announcements;
using Slotter.Bookables;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Localization;
using Slotter.Tests.Bookables;
using Slotter.Tests.Bookings;

namespace Slotter.Tests.Localization;

/// <summary>Saving translations through the services (content-translations; content language English).</summary>
public sealed class ContentTranslationServiceTests : BookingTestBase
{
    private static Dictionary<string, ContentTranslation> German(string? name, string? description = null) =>
        new() { ["de"] = new ContentTranslation(name, description) };

    [Fact]
    public async Task Resource_keeps_a_trimmed_German_name_and_logs_the_content_language_name()
    {
        await InitAsync();

        var id = await CreateResourceAsync("Laser cutter", r => r.Translations = German(" Lasercutter ", " "));

        var resource = (await Resources.GetAsync(id))!;
        Assert.Equal(new ContentTranslation("Lasercutter"), resource.Translations["de"]);
        Assert.Contains(await F.EventsAsync(), e => e.Type == EventTypes.Resources.Created && e.SubjectName == "Laser cutter");
    }

    [Fact]
    public async Task Resource_name_must_be_unique_in_German()
    {
        await InitAsync();
        await CreateResourceAsync("Laser cutter", r => r.Translations = German("Lasercutter"));
        await CreateResourceAsync("Plotter");

        var taken = ResourceRulesTests.Valid("Laser cutter 2", await TestGroups.IdAsync(Scope.ServiceProvider));
        taken.DefaultScheduleId = Lab;
        taken.Translations = German("lasercutter");
        var untranslated = ResourceRulesTests.Valid("Cutting plotter", await TestGroups.IdAsync(Scope.ServiceProvider));
        untranslated.DefaultScheduleId = Lab;
        untranslated.Translations = German("Plotter");

        var first = Assert.Single((await Resources.SaveAsync(Admin, taken)).Errors);
        var second = Assert.Single((await Resources.SaveAsync(Admin, untranslated)).Errors);
        Assert.Equal((ResourceIssueCodes.NameDuplicate, "Name:de"), (first.Code, first.Field));
        Assert.Equal((ResourceIssueCodes.NameDuplicate, "Name:de"), (second.Code, second.Field));
    }

    [Fact]
    public async Task Too_long_translation_is_rejected_at_the_German_field()
    {
        await InitAsync();
        var r = ResourceRulesTests.Valid("Laser cutter", await TestGroups.IdAsync(Scope.ServiceProvider));
        r.DefaultScheduleId = Lab;
        r.Translations = German(new string('x', Resource.NameMaxLength + 1));

        var issue = Assert.Single((await Resources.SaveAsync(Admin, r)).Errors);

        Assert.Equal((ResourceIssueCodes.NameTooLong, "Name:de"), (issue.Code, issue.Field));
    }

    [Fact]
    public async Task Group_name_must_be_unique_in_German()
    {
        await InitAsync();
        var groups = Scope.ServiceProvider.GetRequiredService<ResourceGroupService>();
        Assert.True((await groups.SaveAsync(Admin, new ResourceGroup { DefaultScheduleId = Lab, Name = "Printers", Translations = German("Drucker") })).Succeeded);

        var issue = Assert.Single((await groups.SaveAsync(Admin, new ResourceGroup { DefaultScheduleId = Lab, Name = "3D printers", Translations = German("drucker") })).Errors);

        Assert.Equal((ResourceIssueCodes.NameDuplicate, "Name:de"), (issue.Code, issue.Field));
    }

    [Fact]
    public async Task Option_and_value_translations_are_saved_and_values_unique_in_German()
    {
        await InitAsync();
        var options = Scope.ServiceProvider.GetRequiredService<ResourceOptionService>();
        var option = await CreateOptionAsync("Material",
            new ResourceOptionValue { Name = "Wood", UsableByAll = true, Translations = German("Holz") },
            new ResourceOptionValue { Name = "Acrylic", UsableByAll = true });
        option.Translations = German("Werkstoff", "Was geschnitten wird");
        Assert.True((await options.SaveAsync(Admin, option)).Succeeded);

        var saved = (await options.GetAsync(option.Id))!;
        Assert.Equal(new ContentTranslation("Werkstoff", "Was geschnitten wird"), saved.Translations["de"]);
        Assert.Equal(new ContentTranslation("Holz"), saved.Values.Single(v => v.Name == "Wood").Translations["de"]);

        saved.Values.Single(v => v.Name == "Acrylic").Translations = German("holz");
        var issue = Assert.Single((await options.SaveAsync(Admin, saved)).Errors);
        Assert.Equal((ResourceIssueCodes.ValueNameDuplicate, "Value[1]:de"), (issue.Code, issue.Field));
    }

    [Fact]
    public async Task Announcement_translations_are_saved_and_checked()
    {
        await InitAsync();
        var service = Scope.ServiceProvider.GetRequiredService<AnnouncementService>();

        var tooLong = await service.SaveAsync(Admin, new Announcement
        {
            Title = "Closed on Friday", Text = "Closed", Audience = AnnouncementAudience.Everyone,
            Translations = German(new string('x', Announcement.TitleMaxLength + 1)),
        });
        var saved = await service.SaveAsync(Admin, new Announcement
        {
            Title = "Closed on Friday", Text = "Closed", Audience = AnnouncementAudience.Everyone,
            Translations = German("Freitag geschlossen", "Zu\r\nbis Montag"),
        });

        var issue = Assert.Single(tooLong.Errors);
        Assert.Equal((AnnouncementIssueCode.TitleTooLong, "Title:de"), (issue.Code, issue.Field));
        Assert.Equal(new ContentTranslation("Freitag geschlossen", "Zu\nbis Montag"), (await service.GetAsync(saved.Id!.Value))!.Translations["de"]);
    }

    [Fact]
    public async Task Event_from_a_template_gets_the_template_translations()
    {
        await InitAsync();
        var templates = Scope.ServiceProvider.GetRequiredService<EventTemplateService>();
        var events = Scope.ServiceProvider.GetRequiredService<EventService>();
        var result = await templates.SaveAsync(Admin, null, new EventTemplateInput("Laser cutter introduction", null, 90, null, null, null, [])
        {
            Translations = German("Einführung Lasercutter"),
        });
        Assert.True(result.Succeeded);
        var template = (await templates.GetAsync(Admin, result.Id!.Value))!;

        var input = template.NewEvent(new DateTime(2030, 1, 17, 9, 45, 0), Assistant.Id);
        var created = await events.SaveAsync(Admin, null, null, input, null);

        Assert.True(created.Succeeded, string.Join(", ", created.Problems.Select(p => p.Code)));
        Assert.Equal("Einführung Lasercutter", (await events.GetAsync(Admin, created.Id!.Value))!.Translations["de"].Name);
    }

    [Fact]
    public async Task Event_translation_too_long_is_rejected_at_the_German_field()
    {
        await InitAsync();
        var events = Scope.ServiceProvider.GetRequiredService<EventService>();

        var result = await events.SaveAsync(Admin, null, null,
            new EventInput("Workshop", null, new DateTime(2030, 1, 17, 9, 0, 0), new DateTime(2030, 1, 17, 10, 0, 0), null, null, Assistant.Id, [])
            {
                Translations = German(null, new string('x', Event.DescriptionMaxLength + 1)),
            }, null);

        var problem = Assert.Single(result.Problems);
        Assert.Equal((EventProblemCode.DescriptionTooLong, "Description:de"), (problem.Code, problem.Field));
    }
}
