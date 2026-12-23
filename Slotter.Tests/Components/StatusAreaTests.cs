using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using MudBlazor.Translations;
using Slotter.Components.Shared;

namespace Slotter.Tests.Components;

public sealed class StatusAreaTests : IAsyncDisposable
{
    private readonly BunitContext context = new();

    public StatusAreaTests()
    {
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddLocalization();
        context.Services.AddMudServices();
        context.Services.AddScoped<StatusMessages>();
    }

    private StatusMessages Status => context.Services.GetRequiredService<StatusMessages>();

    private IRenderedComponent<StatusArea> Render(string name = StatusMessages.PageArea) =>
        context.Render<StatusArea>(p => p.Add(a => a.Name, name));

    [Fact]
    public void Errors_go_to_the_alert_region_and_others_to_the_status_region()
    {
        var area = Render();
        Status.Show(StatusMessages.PageArea, StatusMessage.Error("Not saved."), StatusMessage.Warning("Email failed."),
            StatusMessage.Success("Saved."));

        area.WaitForAssertion(() =>
        {
            Assert.Equal("Not saved.", area.Find("[role='alert']").TextContent.Trim());
            var status = area.Find("[role='status']").TextContent;
            Assert.Contains("Email failed.", status);
            Assert.Contains("Saved.", status);
        });
    }

    [Fact]
    public void Regions_exist_before_any_message()
    {
        var area = Render();

        Assert.Single(area.FindAll("[role='alert']"));
        Assert.Single(area.FindAll("[role='status']"));
        Assert.Empty(area.FindAll(".mud-alert"));
    }

    [Fact]
    public void Close_button_dismisses_the_message()
    {
        var area = Render();
        Status.Show(StatusMessages.PageArea, StatusMessage.Success("Saved."));
        area.WaitForAssertion(() => Assert.Single(area.FindAll(".mud-alert")));

        area.InvokeAsync(() => area.Find(".mud-alert button").Click());

        area.WaitForAssertion(() => Assert.Empty(area.FindAll(".mud-alert")));
        Assert.Empty(Status.Messages);
    }

    [Fact]
    public void Focus_target_after_a_dismiss_is_a_named_group()
    {
        var root = Render().Find("[data-testid='status-area']");

        Assert.Equal(("group", "-1", "Status messages"), (root.GetAttribute("role"), root.GetAttribute("tabindex"), root.GetAttribute("aria-label")));
    }

    [Fact]
    public void Close_button_has_an_accessible_name()
    {
        var area = Render();
        Status.Show(StatusMessages.PageArea, StatusMessage.Success("Saved."));

        area.WaitForAssertion(() => Assert.False(string.IsNullOrWhiteSpace(area.Find(".mud-alert button").GetAttribute("aria-label"))));
    }

    [Fact]
    public void Close_button_name_is_translated()
    {
        var culture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");
            context.Services.AddMudTranslations();
            var area = Render();
            Status.Show(StatusMessages.PageArea, StatusMessage.Success("Gespeichert."));

            area.WaitForAssertion(() => Assert.Equal("Schließen", area.Find(".mud-alert button").GetAttribute("aria-label")));
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }

    [Fact]
    public void Page_area_shows_messages_of_an_area_that_is_not_rendered()
    {
        var page = Render();
        Status.Show(StatusMessages.FormArea, StatusMessage.Error("Not saved."));
        page.WaitForAssertion(() => Assert.Contains("Not saved.", page.Markup));

        var form = Render(StatusMessages.FormArea);

        form.WaitForAssertion(() => Assert.Contains("Not saved.", form.Markup));
        page.WaitForAssertion(() => Assert.DoesNotContain("Not saved.", page.Markup));
    }

    [Fact]
    public void Page_being_left_does_not_show_a_set_kept_for_the_next_page()
    {
        var area = Render();

        Status.ShowOnNextPage(StatusMessage.Success("Saved."));

        area.Render();
        Assert.Empty(area.FindAll(".mud-alert"));
    }

    [Fact]
    public void Repeated_message_is_rendered_again()
    {
        var area = Render();
        Status.Show(StatusMessages.PageArea, StatusMessage.Error("Not saved."));
        area.WaitForAssertion(() => Assert.Single(area.FindAll(".mud-alert")));
        var first = area.Find(".mud-alert");

        Status.Show(StatusMessages.PageArea, StatusMessage.Error("Not saved."));

        area.WaitForAssertion(() => Assert.NotSame(first, area.Find(".mud-alert")));
    }

    [Fact]
    public void Errors_and_warnings_scroll_into_view_but_success_does_not()
    {
        var module = context.JSInterop.SetupModule("./Components/Shared/StatusArea.razor.js");
        module.SetupVoid("reveal", _ => true).SetVoidResult();
        var area = Render();

        Status.Show(StatusMessages.PageArea, StatusMessage.Success("Saved."));
        area.WaitForAssertion(() => Assert.Single(area.FindAll(".mud-alert")));
        Assert.Empty(module.Invocations["reveal"]);

        Status.Show(StatusMessages.PageArea, StatusMessage.Error("Not saved."));
        area.WaitForAssertion(() => Assert.Single(module.Invocations["reveal"]));

        Status.Show(StatusMessages.PageArea, StatusMessage.Warning("Email failed."));
        area.WaitForAssertion(() => Assert.Equal(2, module.Invocations["reveal"].Count));
    }

    [Fact]
    public async Task Failed_scrolling_keeps_the_message_and_disposing_releases_the_script()
    {
        var module = context.JSInterop.SetupModule("./Components/Shared/StatusArea.razor.js");
        module.SetupVoid("reveal", _ => true).SetException(new Microsoft.JSInterop.JSException("No layout."));
        var area = Render();

        Status.Show(StatusMessages.PageArea, StatusMessage.Error("Not saved."));
        area.WaitForAssertion(() => Assert.Single(module.Invocations["reveal"]));
        Assert.Single(area.FindAll(".mud-alert"));

        await area.Instance.DisposeAsync();
        Assert.Contains(context.JSInterop.Invocations, i => i.Identifier == "import");
    }

    [Fact]
    public void Every_page_renders_a_status_area()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Slotter.slnx")))
        {
            dir = dir.Parent;
        }

        var pages = Directory.EnumerateFiles(Path.Combine(dir!.FullName, "Slotter", "Components", "Pages"), "*.razor",
            SearchOption.AllDirectories).Where(f => File.ReadLines(f).Any(l => l.StartsWith("@page", StringComparison.Ordinal))).ToList();

        Assert.NotEmpty(pages);
        Assert.Empty(pages.Where(f => !File.ReadAllText(f).Contains("<StatusArea", StringComparison.Ordinal)).Select(Path.GetFileName));
    }

    [Fact]
    public void No_type_uses_toasts()
    {
        // Components inject through properties, services through constructors (primary constructors become fields).
        const System.Reflection.BindingFlags members = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public
            | System.Reflection.BindingFlags.NonPublic;
        var snackbar = typeof(MudBlazor.ISnackbar);
        var withSnackbar = typeof(StatusArea).Assembly.GetTypes().Where(t =>
                t.GetProperties(members).Any(p => p.PropertyType == snackbar)
                || t.GetFields(members).Any(f => f.FieldType == snackbar)
                || t.GetConstructors(members).Any(c => c.GetParameters().Any(p => p.ParameterType == snackbar)))
            .Select(t => t.Name);

        Assert.Empty(withSnackbar);
    }

    public ValueTask DisposeAsync() => context.DisposeAsync();
}
