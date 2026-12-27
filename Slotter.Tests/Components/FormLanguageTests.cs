using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Slotter.Announcements;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Components.Pages.Announcements;
using Slotter.Components.Pages.Bookables;
using Slotter.Localization;

namespace Slotter.Tests.Components;

/// <summary>Form language selection and translatable fields (content-translations-ui).</summary>
public sealed class FormLanguageTests : PageTestContext
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
    }

    private static Dictionary<string, ContentTranslation> German(string? name, string? description = null) =>
        new() { ["de"] = new ContentTranslation(name, description) };

    private async Task<int> GroupAsync(string name, Dictionary<string, ContentTranslation>? translations = null, string? description = null)
    {
        var result = await WithAsync<ResourceGroupService, ResourceResult>(s =>
            s.SaveAsync(User, new ResourceGroup { Name = name, Description = description, Translations = translations ?? [] }));
        Assert.True(result.Succeeded);
        return result.Id!.Value;
    }

    private IRenderedComponent<ResourceGroupEdit> RenderGroup(int? id = null)
    {
        var page = RenderPage<ResourceGroupEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");
        return page;
    }

    /// <summary>Selects the form language; items carry a mark for missing translations next to the name.</summary>
    private async Task LanguageAsync<TComponent>(IRenderedComponent<TComponent> page, string language) where TComponent : IComponent
    {
        var input = page.Find("[data-testid='form-language']");
        await page.InvokeAsync(() => input.Closest(".mud-input-control")!.MouseDownAsync(new MouseEventArgs()));
        var popovers = Popovers!;
        popovers.WaitForAssertion(() => Assert.Contains(popovers.FindAll(".mud-list-item span"), i => i.TextContent.Trim() == language));
        await popovers.InvokeAsync(() => popovers.FindAll(".mud-list-item span").First(i => i.TextContent.Trim() == language)
            .Closest(".mud-list-item")!.ClickAsync(new MouseEventArgs()));
    }

    private static string Missing(IRenderedComponent<ResourceGroupEdit> page) =>
        string.Join(" ", page.FindAll(".mud-input-helper-text").Select(h => h.TextContent.Trim()));

    [Fact]
    public async Task German_name_is_entered_next_to_the_content_value_and_saved_with_it()
    {
        var page = RenderGroup();
        Assert.Contains("English (default)", page.Find("[data-testid='form-language']").GetAttribute("value"));
        await FillAsync(page, "Name", "Printers");
        await LanguageAsync(page, "German");

        var name = page.Find("[data-testid='name']");
        Assert.Equal("Printers", name.GetAttribute("placeholder"));
        Assert.Contains("Default: Printers", page.Markup);
        await FillAsync(page, "Name", "Drucker");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resource-groups", Navigation.Uri));
        var saved = await DbAsync(db => db.ResourceGroups.SingleAsync());
        Assert.Equal(("Printers", "Drucker"), (saved.Name, saved.Translations["de"].Name));
    }

    [Fact]
    public async Task Switching_back_keeps_the_content_values()
    {
        var page = RenderGroup();
        await FillAsync(page, "Name", "Printers");
        await LanguageAsync(page, "German");
        await FillAsync(page, "Name", "Drucker");
        await LanguageAsync(page, "English (default)");

        Assert.Equal("Printers", page.Find("[data-testid='name']").GetAttribute("value"));
    }

    [Fact]
    public async Task Missing_translations_are_marked()
    {
        var withDescription = await GroupAsync("Printers", German("Drucker"), "3D printers");
        var complete = await GroupAsync("Plotters", German("Plotter"));

        Assert.Contains("Missing translations: German", Missing(RenderGroup(withDescription)));
        Assert.DoesNotContain("Missing translations", Missing(RenderGroup(complete)));
    }

    [Fact]
    public async Task Cleared_translation_falls_back_to_the_content_value()
    {
        var id = await GroupAsync("Printers", German("Drucker"));
        var page = RenderGroup(id);
        await LanguageAsync(page, "German");
        await FillAsync(page, "Name", "");
        Assert.Contains("Missing translations: German", Missing(page));
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resource-groups", Navigation.Uri));
        Assert.Empty((await DbAsync(db => db.ResourceGroups.SingleAsync())).Translations);
    }

    [Fact]
    public async Task Error_of_a_translation_names_its_language()
    {
        await GroupAsync("Printers", German("Drucker"));
        var page = RenderGroup();
        await FillAsync(page, "Name", "3D printers");
        await LanguageAsync(page, "German");
        await FillAsync(page, "Name", "Drucker");
        await LanguageAsync(page, "English (default)");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Errors in: German", page.Markup));
        await LanguageAsync(page, "German");
        page.WaitForAssertion(() => Assert.Contains("German: ", page.Find(".mud-input-error").TextContent));
    }

    [Fact]
    public async Task Content_language_error_is_marked_while_another_language_is_selected()
    {
        var page = RenderGroup();
        await LanguageAsync(page, "German");
        await FillAsync(page, "Name", "Drucker");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Errors in: English", page.Markup));
    }

    [Fact]
    public async Task Option_value_translations_are_saved_and_duplicated_with_the_copy_mark()
    {
        var page = RenderPage<ResourceOptionEdit>();
        page.WaitForElement("input");
        await FillAsync(page, "Internal name", "Material");
        await FillAsync(page, "Value", "PLA");
        await LanguageAsync(page, "German");
        await FillAsync(page, "Value", "PLA-Kunststoff");
        await ClickAsync(page, "Duplicate PLA");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/resource-options", Navigation.Uri));
        var values = await DbAsync(db => db.ResourceOptionValues.OrderBy(v => v.Position).ToListAsync());
        Assert.Equal(["PLA-Kunststoff", "PLA-Kunststoff (Kopie)"], values.Select(v => v.Translations["de"].Name));
    }

    [Fact]
    public async Task Copied_announcement_keeps_the_translations_with_the_copy_mark()
    {
        var id = await WithAsync<AnnouncementService, AnnouncementResult>(s => s.SaveAsync(User, new Announcement
        {
            Title = "Closed on Friday", Text = "Details follow.", Translations = German("Freitag geschlossen", "Details folgen."),
        }));
        Navigation.NavigateTo($"announcements/new?copy={id.Id}");
        var page = RenderPage<AnnouncementEdit>();
        page.WaitForElement("input");
        await LanguageAsync(page, "German");

        Assert.Equal("Freitag geschlossen (Kopie)", page.Find("[data-testid='ann-title']").GetAttribute("value"));
    }
}
