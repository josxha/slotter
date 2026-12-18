using System.Globalization;
using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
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

    protected SlotterWebFactory App { get; } = new();

    protected BunitContext Context { get; } = new();

    /// <summary>The signed-in user that pages get as authentication state; set by <see cref="SignInAsync"/>.</summary>
    protected ClaimsPrincipal User { get; private set; } = new(new ClaimsIdentity());

    protected NavigationManager Navigation => Context.Services.GetRequiredService<NavigationManager>();

    public virtual Task InitializeAsync()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
        _scope = App.Services.CreateScope();
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.Services.AddMudServices(options => options.SnackbarConfiguration.ShowTransitionDuration = 0);
        Context.Services.AddFallbackServiceProvider(_scope.ServiceProvider);
        return Task.CompletedTask;
    }

    public virtual async Task DisposeAsync()
    {
        await Context.DisposeAsync();
        _scope?.Dispose();
        await App.DisposeAsync();
    }

    /// <summary>Creates account <paramref name="userName"/> with <paramref name="permissions"/> and uses it as the signed-in user.</summary>
    protected async Task<ApplicationUser> SignInAsync(string userName, params string[] permissions)
    {
        var user = await App.CreateUserAsync(userName, permissions);
        using var scope = App.Services.CreateScope();
        User = await scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>().CreateAsync(user);
        return user;
    }

    /// <summary>Runs <paramref name="action"/> with a service of the application in its own scope.</summary>
    protected async Task<TResult> WithAsync<TService, TResult>(Func<TService, Task<TResult>> action) where TService : notnull
    {
        using var scope = App.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    /// <summary>The dialog provider of the last <see cref="RenderPage{TPage}"/>; dialogs and message boxes render here.</summary>
    protected IRenderedComponent<MudDialogProvider>? Dialogs { get; private set; }

    /// <summary>Renders page <typeparamref name="TPage"/> for <see cref="User"/> next to the providers MudBlazor needs.</summary>
    protected IRenderedComponent<TPage> RenderPage<TPage>(Action<ComponentParameterCollectionBuilder<TPage>>? parameters = null)
        where TPage : IComponent
    {
        if (Dialogs is null)
        {
            Context.Render<MudPopoverProvider>();
            Dialogs = Context.Render<MudDialogProvider>();
            Context.Render<MudSnackbarProvider>();
        }

        var state = Task.FromResult(new AuthenticationState(User));
        return Context.Render<TPage>(p =>
        {
            p.AddCascadingValue(state);
            parameters?.Invoke(p);
        });
    }

    /// <summary>The input or text area labelled <paramref name="label"/>.</summary>
    protected static AngleSharp.Dom.IElement Field<TComponent>(IRenderedComponent<TComponent> cut, string label) where TComponent : IComponent
    {
        var target = cut.FindAll("label").Single(l => l.TextContent.Trim().TrimEnd('*').Trim() == label);
        return cut.Find($"#{target.GetAttribute("for")}");
    }

    /// <summary>Enters <paramref name="value"/> into the field labelled <paramref name="label"/>.</summary>
    protected static Task FillAsync<TComponent>(IRenderedComponent<TComponent> cut, string label, string value) where TComponent : IComponent =>
        cut.InvokeAsync(() => Field(cut, label).ChangeAsync(new ChangeEventArgs { Value = value }));

    /// <summary>
    /// Clicks the button with text or label <paramref name="text"/>. The returned task ends when the handler ends, so do not
    /// await it before answering a dialog that the handler opens.
    /// </summary>
    protected static Task ClickAsync<TComponent>(IRenderedComponent<TComponent> cut, string text) where TComponent : IComponent =>
        cut.InvokeAsync(() => cut.FindAll("button")
            .Single(b => b.TextContent.Trim() == text || b.GetAttribute("aria-label") == text)
            .ClickAsync(new MouseEventArgs()));

    /// <summary>Waits for the open dialog's button <paramref name="text"/> and clicks it.</summary>
    protected async Task AnswerDialogAsync(string text)
    {
        var dialogs = Dialogs!;
        dialogs.WaitForAssertion(() => Assert.Contains(dialogs.FindAll("button"), b => b.TextContent.Trim() == text));
        await ClickAsync(dialogs, text);
    }

    /// <summary>Texts of the snackbars shown so far.</summary>
    protected IEnumerable<string> Snackbars() =>
        Context.Services.GetRequiredService<ISnackbar>().ShownSnackbars.Select(s => s.Message ?? "");
}
