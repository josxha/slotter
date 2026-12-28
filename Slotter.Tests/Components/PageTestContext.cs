using System.Globalization;
using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Components.Shared;
using Slotter.OpeningHours;
using Slotter.Tests.Authorization;
using Slotter.Tests.Bookables;
using Slotter.Tests.OpeningHours;
using Microsoft.EntityFrameworkCore;
using Slotter.Data;
using Slotter.Tests.Web;

namespace Slotter.Tests.Components;

/// <summary>
/// Renders interactive pages with bUnit against the real application services and a test database (<see cref="SlotterWebFactory"/>).
/// bUnit supplies the renderer, navigation and JavaScript interop (loose mode); MudBlazor services are registered on bUnit's
/// side so that they use its interop. Everything else falls back to a scope of the application.
/// </summary>
public abstract class PageTestContext : IAsyncLifetime
{
    private IServiceScope? _scope;

    /// <summary>Monday of the test week; the clock starts at 09:00 local time on this day.</summary>
    protected static readonly DateTime Monday = new(2027, 1, 4);

    protected AccessControlFixture.ManualTimeProvider Clock { get; } = new();

    protected SlotterWebFactory App { get; }

    private int? _lab;

    protected PageTestContext()
    {
        Clock.SetLocal(Monday.AddHours(9));
        App = new ClockedApp(Clock);
    }

    /// <summary>The application with the test clock.</summary>
    private sealed class ClockedApp(TimeProvider clock) : SlotterWebFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services => services.AddSingleton(clock));
        }
    }

    protected BunitContext Context { get; } = new();

    /// <summary>The signed-in user that pages get as authentication state; set by <see cref="SignInAsync"/>.</summary>
    protected ClaimsPrincipal User { get; private set; } = new(new ClaimsIdentity());

    protected NavigationManager Navigation => Context.Services.GetRequiredService<NavigationManager>();

    public virtual Task InitializeAsync()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
        _scope = App.Services.CreateScope();
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.Services.AddMudServices();
        // On bUnit's side, so status messages follow bUnit's navigation and reach the rendered status areas.
        Context.Services.AddScoped<StatusMessages>();
        Context.Services.AddFallbackServiceProvider(_scope.ServiceProvider);
        // bUnit registers a placeholder; pages check the application's policies.
        Context.Services.AddSingleton(_scope.ServiceProvider.GetRequiredService<IAuthorizationService>());
        return Task.CompletedTask;
    }

    public virtual async Task DisposeAsync()
    {
        await Context.DisposeAsync();
        _scope?.Dispose();
        await App.DisposeAsync();
    }

    /// <summary>
    /// Registers application service <typeparamref name="TService"/> on bUnit's side, for services that open dialogs or show
    /// status messages and so need bUnit's MudBlazor services or <see cref="Slotter.Components.Shared.StatusMessages"/>. Its other dependencies come from the application.
    /// </summary>
    protected void UseOnRendererSide<TService>() where TService : class =>
        Context.Services.AddScoped(_ => ActivatorUtilities.CreateInstance<TService>(Context.Services));

    /// <summary>Creates account <paramref name="userName"/> with <paramref name="permissions"/> and uses it as the signed-in user.</summary>
    protected async Task<ApplicationUser> SignInAsync(string userName, params string[] permissions)
    {
        var user = await App.CreateUserAsync(userName, permissions);
        await ActAsAsync(user);
        return user;
    }

    /// <summary>Uses <paramref name="user"/> as the signed-in user of pages rendered from now on.</summary>
    protected async Task ActAsAsync(ApplicationUser user)
    {
        using var scope = App.Services.CreateScope();
        User = await scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>().CreateAsync(user);
    }

    /// <summary>Runs <paramref name="action"/> with a service of the application in its own scope.</summary>
    protected async Task<TResult> WithAsync<TService, TResult>(Func<TService, Task<TResult>> action) where TService : notnull
    {
        using var scope = App.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    /// <summary>The popover provider of the last <see cref="RenderPage{TPage}"/>; open select lists and menus render here.</summary>
    protected IRenderedComponent<MudPopoverProvider>? Popovers { get; private set; }

    /// <summary>The dialog provider of the last <see cref="RenderPage{TPage}"/>; dialogs and message boxes render here.</summary>
    protected IRenderedComponent<MudDialogProvider>? Dialogs { get; private set; }

    /// <summary>Runs <paramref name="query"/> on a new database context of the application.</summary>
    protected async Task<TResult> DbAsync<TResult>(Func<ApplicationDbContext, Task<TResult>> query)
    {
        using var scope = App.Services.CreateScope();
        await using var db = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        return await query(db);
    }

    /// <summary>Id of opening hours "Lab" (Monday–Friday 12:00–18:00); created on first use.</summary>
    protected async Task<int> LabAsync() => _lab ??= (await WithAsync<OpeningHoursService, OpeningHoursResult>(s =>
        s.SaveAsync(User, new OpeningHoursSchedule { Name = "Lab" }.OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Friday, "12:00", "18:00")))).Id!.Value;

    /// <summary>Saves <paramref name="group"/>; without default opening hours it gets "Lab".</summary>
    protected async Task<ResourceResult> SaveGroupAsync(ResourceGroup group)
    {
        group.DefaultScheduleId ??= await LabAsync();
        return await WithAsync<ResourceGroupService, ResourceResult>(s => s.SaveAsync(User, group));
    }

    /// <summary>Creates resource <paramref name="name"/>, bookable by all, with opening hours "Lab" (Monday–Friday 12:00–18:00).</summary>
    protected async Task<int> ResourceAsync(string name, Action<Resource>? configure = null)
    {
        var resource = ResourceRulesTests.Valid(name, await DbAsync(TestGroups.IdAsync));
        resource.DefaultScheduleId = await LabAsync();
        resource.BookableByAll = true;
        configure?.Invoke(resource);
        var result = await WithAsync<ResourceService, ResourceResult>(s => Bookables.TestSets.SaveAsync(s, User, resource));
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id!.Value;
    }

    /// <summary>Books <paramref name="resourceId"/> for <paramref name="user"/> from <paramref name="start"/> to <paramref name="end"/> (local times).</summary>
    protected async Task<int> BookAsync(ApplicationUser user, int resourceId, DateTime start, DateTime end)
    {
        var request = new BookingRequest(user.Id, start, end, resourceId, []);
        var result = await WithAsync<BookingService, BookingResult>(s => s.CreateAsync(AccessControlFixture.Principal(user), request));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
        return result.Id!.Value;
    }

    /// <summary>Renders page <typeparamref name="TPage"/> for <see cref="User"/> next to the providers MudBlazor needs.</summary>
    protected IRenderedComponent<TPage> RenderPage<TPage>(Action<ComponentParameterCollectionBuilder<TPage>>? parameters = null)
        where TPage : IComponent
    {
        if (Dialogs is null)
        {
            Popovers = Context.Render<MudPopoverProvider>();
            Dialogs = Context.Render<MudDialogProvider>();
        }

        var state = Task.FromResult(new AuthenticationState(User));
        return Context.Render<TPage>(p =>
        {
            p.AddCascadingValue(state);
            parameters?.Invoke(p);
        });
    }

    /// <summary>
    /// The input or text area labelled <paramref name="label"/>. With several fields of that label (e.g. one per row), pass
    /// <paramref name="nth"/>.
    /// </summary>
    protected static AngleSharp.Dom.IElement Field<TComponent>(IRenderedComponent<TComponent> cut, string label, int? nth = null)
        where TComponent : IComponent
    {
        var labels = cut.FindAll("label").Where(l => l.GetAttribute("for") is not null && l.TextContent.Trim().TrimEnd('*').Trim() == label).ToList();
        var target = nth is { } n ? labels[n] : Assert.Single(labels);
        return cut.Find($"#{target.GetAttribute("for")}");
    }

    /// <summary>Enters <paramref name="value"/> into the field labelled <paramref name="label"/>.</summary>
    protected static Task FillAsync<TComponent>(IRenderedComponent<TComponent> cut, string label, string value, int? nth = null)
        where TComponent : IComponent =>
        cut.InvokeAsync(() => Field(cut, label, nth).ChangeAsync(new ChangeEventArgs { Value = value }));

    /// <summary>Types <paramref name="value"/> into the immediate (search) field labelled <paramref name="label"/>.</summary>
    protected static Task TypeAsync<TComponent>(IRenderedComponent<TComponent> cut, string label, string value) where TComponent : IComponent =>
        cut.InvokeAsync(() => Field(cut, label).InputAsync(new ChangeEventArgs { Value = value }));

    /// <summary>Chooses the radio button, check box or switch with the text <paramref name="text"/>; <paramref name="nth"/> as for <see cref="Field{TComponent}"/>.</summary>
    protected static Task ChooseAsync<TComponent>(IRenderedComponent<TComponent> cut, string text, int? nth = null) where TComponent : IComponent
    {
        var labels = cut.FindAll("label").Where(l => l.QuerySelector("input[type='radio'], input[type='checkbox']") is not null
                                                     && l.TextContent.Trim() == text).ToList();
        var label = nth is { } n ? labels[n] : Assert.Single(labels);
        var input = label.QuerySelector("input")!;
        // Switches react to change events, check boxes and radio buttons to clicks.
        return input.HasAttribute("blazor:onchange")
            ? cut.InvokeAsync(() => input.ChangeAsync(new ChangeEventArgs { Value = !input.HasAttribute("checked") }))
            : cut.InvokeAsync(() => input.ClickAsync(new MouseEventArgs()));
    }

    /// <summary>
    /// Clicks the button with text or label <paramref name="text"/>. The returned task ends when the handler ends, so do not
    /// await it before answering a dialog that the handler opens.
    /// </summary>
    protected static Task ClickAsync<TComponent>(IRenderedComponent<TComponent> cut, string text) where TComponent : IComponent =>
        cut.InvokeAsync(() => cut.FindAll("button")
            .Single(b => b.TextContent.Trim() == text || b.GetAttribute("aria-label") == text)
            .ClickAsync(new MouseEventArgs()));

    /// <summary>
    /// Opens the select labelled <paramref name="label"/> and clicks its item <paramref name="item"/>. With several selects of that
    /// label, <paramref name="nth"/> picks one (from 0).
    /// </summary>
    protected async Task SelectAsync<TComponent>(IRenderedComponent<TComponent> cut, string label, string item, int? nth = null)
        where TComponent : IComponent
    {
        var matches = cut.FindAll("[role='combobox']").Where(i => i.GetAttribute("aria-label") == label).ToList();
        var input = nth is { } n ? matches[n] : Assert.Single(matches);
        await cut.InvokeAsync(() => input.Closest(".mud-input-control")!.MouseDownAsync(new MouseEventArgs()));
        var popovers = Popovers!;
        popovers.WaitForAssertion(() => Assert.Contains(popovers.FindAll(".mud-list-item"), i => i.TextContent.Trim() == item));
        await popovers.InvokeAsync(() => popovers.FindAll(".mud-list-item").First(i => i.TextContent.Trim() == item).ClickAsync(new MouseEventArgs()));
    }

    /// <summary>Waits for the open dialog's button <paramref name="text"/> and clicks it.</summary>
    protected async Task AnswerDialogAsync(string text)
    {
        var dialogs = Dialogs!;
        dialogs.WaitForAssertion(() => Assert.Contains(dialogs.FindAll("button"), b => b.TextContent.Trim() == text));
        await ClickAsync(dialogs, text);
    }

    /// <summary>Waits up to five seconds for <paramref name="condition"/>, e.g. a saved value after a click whose handler runs on.</summary>
    protected static async Task EventuallyAsync(Func<Task<bool>> condition)
    {
        for (var i = 0; i < 50 && !await condition(); i++)
        {
            await Task.Delay(100);
        }

        Assert.True(await condition());
    }

    /// <summary>Texts of the status messages shown now: those of the last action.</summary>
    protected IEnumerable<string> StatusMessages() =>
        Context.Services.GetRequiredService<StatusMessages>().Messages.Select(m => m.Text);
}
