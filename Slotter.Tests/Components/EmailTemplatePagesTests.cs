using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Radzen.Blazor;
using Slotter.Authorization;
using Slotter.Components.Pages.EmailTemplates;
using Slotter.Email;

namespace Slotter.Tests.Components;

/// <summary>Email template list and edit page (email-templates-ui).</summary>
public sealed class EmailTemplatePagesTests : PageTestContext
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        // Radzen's services need bUnit's navigation manager, not the application's.
        Radzen.ServiceCollectionExtensions.AddRadzenComponents(Context.Services);
        await SignInAsync("admin", [.. Permissions.All]);
    }

    private Task CustomizeAsync(string type, string culture, string subject, string body = "<p>Hello {RecipientName}</p>",
        string action = "Open") =>
        WithAsync<EmailTemplateService, List<EmailTemplateIssue>>(async s =>
        {
            var issues = await s.SaveAsync(User, type, culture, new EmailTemplateInput(subject, body, action));
            Assert.Empty(issues);
            return issues;
        });

    private Task<List<EmailTemplate>> StoredAsync() => DbAsync(db => db.EmailTemplates.AsNoTracking().ToListAsync());

    private IRenderedComponent<EmailTemplateEdit> RenderEdit(string slug)
    {
        var page = RenderPage<EmailTemplateEdit>(p => p.Add(x => x.Slug, slug));
        page.WaitForElement("[data-testid='email-state']");
        return page;
    }

    private static string State<T>(IRenderedComponent<T> page) where T : Microsoft.AspNetCore.Components.IComponent =>
        page.Find("[data-testid='email-state']").TextContent.Trim();

    private static Task SetBodyAsync(IRenderedComponent<EmailTemplateEdit> page, string html)
    {
        var editor = page.FindComponent<RadzenHtmlEditor>();
        return page.InvokeAsync(() => editor.Instance.ValueChanged.InvokeAsync(html));
    }

    [Fact]
    public async Task List_shows_every_type_and_marks_customized_languages()
    {
        await CustomizeAsync(EmailTypes.BookingConfirmation, "de", "Gebucht");

        var page = RenderPage<EmailTemplateList>();

        page.WaitForElement("[data-testid='state-BookingConfirmation-de']");
        Assert.Equal(EmailPlaceholders.AllTypes.Count(), page.FindAll("a[href^='email-templates/']").Count);
        Assert.Equal("German: Customized", page.Find("[data-testid='state-BookingConfirmation-de']").TextContent.Trim());
        Assert.Equal("English: Default", page.Find("[data-testid='state-BookingConfirmation-en']").TextContent.Trim());
        Assert.Equal("English: Default", page.Find("[data-testid='state-BookingReminder-en']").TextContent.Trim());
        Assert.NotNull(page.Find("a[href='email-templates/booking-confirmation']"));
        Assert.NotNull(page.Find("[data-testid='email-group-Accounts']"));
    }

    [Fact]
    public void Both_pages_show_that_email_delivery_is_disabled()
    {
        var list = RenderPage<EmailTemplateList>();
        list.WaitForElement("[data-testid='email-disabled']");

        var edit = RenderEdit("booking-reminder");
        Assert.NotNull(edit.Find("[data-testid='email-disabled']"));
    }

    [Fact]
    public void Default_template_is_prefilled_without_reset()
    {
        var page = RenderEdit("booking-reminder");

        Assert.Equal("Reminder: booking {Interval}", Field(page, "Subject").GetAttribute("value"));
        Assert.Equal("Default", State(page));
        Assert.DoesNotContain(page.FindAll("button"), b => b.TextContent.Trim() == "Reset to default");
        Assert.Contains("{Interval}", page.Find("[data-testid='email-placeholders']").TextContent);
    }

    [Fact]
    public void Unknown_type_shows_not_found()
    {
        var page = RenderPage<EmailTemplateEdit>(p => p.Add(x => x.Slug, "no-such-email"));

        page.WaitForAssertion(() => Assert.NotNull(page.Find(".mud-alert-text-error")));
        Assert.Empty(page.FindAll("[data-testid='email-subject']"));
    }

    [Fact]
    public async Task Save_stores_the_template_and_marks_it_customized()
    {
        var page = RenderEdit("booking-reminder");
        await TypeAsync(page, "Subject", "See you soon");

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Equal("Customized", State(page)));
        Assert.Contains("Template saved.", StatusMessages());
        var stored = Assert.Single(await StoredAsync());
        Assert.Equal((EmailTypes.BookingReminder, "en", "See you soon"), (stored.Type, stored.Culture, stored.Subject));
        Assert.Contains(page.FindAll("button"), b => b.TextContent.Trim() == "Reset to default");
    }

    [Fact]
    public async Task Errors_are_shown_at_the_field_and_nothing_is_saved()
    {
        var page = RenderEdit("password-reset-code");
        await SetBodyAsync(page, "<p>Hello {RecipientName}, {Unknown}</p>");
        await TypeAsync(page, "Subject", "");

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Not saved. Correct the marked errors.", StatusMessages()));
        Assert.Contains("Enter a value.", page.Markup);
        Assert.Contains("{Unknown} is not a placeholder of this email.", page.Markup);
        Assert.Contains("{Code} is required.", page.Markup);
        Assert.Empty(await StoredAsync());
        Assert.Equal("Default", State(page));
    }

    [Fact]
    public async Task Preview_shows_unsaved_input_with_example_values()
    {
        var page = RenderEdit("booking-confirmation");

        await SetBodyAsync(page, "<p>Hello {RecipientName}</p><script>alert(1)</script>");
        await TypeAsync(page, "Subject", "Booked {Interval}");

        var preview = page.Find("[data-testid='email-preview-body']").GetAttribute("srcdoc")!;
        Assert.Contains("<p>Hello Jane Doe</p>", preview);
        Assert.DoesNotContain("script", preview);
        Assert.Contains("https://example.org/", preview);
        Assert.DoesNotContain("{Interval}", page.Find("[data-testid='email-preview-subject']").TextContent);
        Assert.StartsWith("Subject: Booked ", page.Find("[data-testid='email-preview-subject']").TextContent.Trim());
    }

    [Fact]
    public async Task Reset_asks_and_shows_the_default()
    {
        await CustomizeAsync(EmailTypes.Invitation, "en", "Welcome");
        var page = RenderEdit("invitation");
        Assert.Equal("Welcome", Field(page, "Subject").GetAttribute("value"));

        var click = ClickAsync(page, "Reset to default");
        await AnswerDialogAsync("Reset to default");
        await click;

        page.WaitForAssertion(() => Assert.Equal("Default", State(page)));
        Assert.Equal("Your {ProductName} account", Field(page, "Subject").GetAttribute("value"));
        Assert.Contains("Template reset to the default.", StatusMessages());
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Reset_can_be_cancelled()
    {
        await CustomizeAsync(EmailTypes.Invitation, "en", "Welcome");
        var page = RenderEdit("invitation");

        var click = ClickAsync(page, "Reset to default");
        await AnswerDialogAsync("Cancel");
        await click;

        Assert.Equal("Customized", State(page));
        Assert.Single(await StoredAsync());
    }

    [Fact]
    public async Task Switching_the_language_loads_its_template()
    {
        await CustomizeAsync(EmailTypes.BookingReminder, "de", "Bis bald");
        var page = RenderEdit("booking-reminder");

        await SelectAsync(page, "Language", "German");

        page.WaitForAssertion(() => Assert.Equal("Bis bald", Field(page, "Subject").GetAttribute("value")));
        Assert.Equal("Customized", State(page));
    }

    [Fact]
    public async Task Switching_the_language_with_unsaved_changes_asks_first()
    {
        var page = RenderEdit("booking-reminder");
        await TypeAsync(page, "Subject", "Changed");

        var select = SelectAsync(page, "Language", "German");
        await AnswerDialogAsync("Cancel");
        await select;
        Assert.Equal("Changed", Field(page, "Subject").GetAttribute("value"));
        page.WaitForAssertion(() => Assert.Equal("English", page.Find("[role='combobox'][aria-label='Language']").TextContent.Trim()));

        select = SelectAsync(page, "Language", "German");
        await AnswerDialogAsync("Discard changes");
        await select;
        page.WaitForAssertion(() => Assert.Equal("Erinnerung: Buchung {Interval}", Field(page, "Subject").GetAttribute("value")));
    }

    [Fact]
    public async Task Placeholder_goes_into_the_subject_when_it_was_focused_last()
    {
        Context.JSInterop.SetupModule("./Components/Shared/EmailBodyEditor.razor.js")
            .Setup<string>("insertAtCaret", _ => true).SetResult("Reminder: booking {Interval} {RecipientName}");
        var page = RenderEdit("booking-reminder");

        await page.InvokeAsync(() => Field(page, "Subject").Closest("[data-testid='email-subject']")!.ParentElement!.FocusInAsync(new FocusEventArgs()));
        await page.InvokeAsync(() => page.Find("[data-testid='placeholder-RecipientName']").ClickAsync(new MouseEventArgs()));

        page.WaitForAssertion(() => Assert.Equal("Reminder: booking {Interval} {RecipientName}", Field(page, "Subject").GetAttribute("value")));
    }

    [Fact]
    public async Task Placeholder_goes_into_the_body_at_the_saved_caret()
    {
        // Radzen reads the toolbar state from the browser after each command.
        Context.JSInterop.Setup<RadzenHtmlEditorCommandState>(_ => true).SetResult(new RadzenHtmlEditorCommandState());
        var page = RenderEdit("booking-reminder");
        var body = page.Find("[data-testid='email-body']");
        await page.InvokeAsync(() => body.FocusInAsync(new FocusEventArgs()));
        await page.InvokeAsync(() => page.Find("[data-testid='email-body']").FocusOutAsync(new FocusEventArgs()));

        await page.InvokeAsync(() => page.Find("[data-testid='placeholder-Interval']").ClickAsync(new MouseEventArgs()));

        Assert.Contains(Context.JSInterop.Invocations, i => i.Arguments.Any(a => a as string == "{Interval}"));
    }
}
