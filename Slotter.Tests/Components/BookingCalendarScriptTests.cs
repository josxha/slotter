using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Slotter.Authorization;
using Slotter.Components.Pages.Bookings;

namespace Slotter.Tests.Components;

/// <summary>A failing call of the booking calendar script is logged and does not end the circuit.</summary>
public sealed class BookingCalendarScriptTests : PageTestContext
{
    private const string Script = "./Components/Pages/Bookings/BookingCalendar.razor.js";

    /// <summary>The first load of the calendar can take longer than bUnit's default wait.</summary>
    private static readonly TimeSpan Load = TimeSpan.FromSeconds(30);

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
        await ResourceAsync("Laser cutter");
    }

    /// <summary>Renders the day view of the test Monday (resource open 12:00–18:00) and waits for its grid.</summary>
    private IRenderedComponent<BookingCalendar> RenderDay()
    {
        ShowDay(Monday);
        var page = RenderPage<BookingCalendar>();
        page.WaitForElement(".cal", Load);
        return page;
    }

    private void ShowDay(DateTime day) => Navigation.NavigateTo($"calendar?view=day&date={day:yyyy-MM-dd}");

    [Fact]
    public void Failed_attach_is_retried_on_the_next_render()
    {
        var script = Context.JSInterop.SetupModule(Script);
        script.SetupVoid("attach", _ => true).SetException(new JSException("script error"));

        var page = RenderDay();
        page.WaitForAssertion(() => Assert.NotEmpty(script.Invocations["attach"]));
        var before = script.Invocations["attach"].Count;

        page.Render();

        // More, not exactly one more: OnParametersSetAsync awaits the reload of the days, so the page renders once when it yields
        // and once when it completes, and each render retries.
        page.WaitForAssertion(() => Assert.True(script.Invocations["attach"].Count > before));
    }

    [Fact]
    public void Attached_script_is_not_attached_again()
    {
        var script = Context.JSInterop.SetupModule(Script);
        script.SetupVoid("attach", _ => true).SetVoidResult();

        var page = RenderDay();
        page.WaitForAssertion(() => Assert.Single(script.Invocations["attach"]));

        page.Render();

        Assert.Single(script.Invocations["attach"]);
    }

    [Fact]
    public void Closed_circuit_during_attach_does_not_throw()
    {
        var script = Context.JSInterop.SetupModule(Script);
        script.SetupVoid("attach", _ => true).SetException(new JSDisconnectedException("closed"));

        // bUnit rethrows an exception of the render cycle, so rendering without one shows that the failure was caught.
        var page = RenderDay();

        page.WaitForAssertion(() => Assert.Single(script.Invocations["attach"]));
    }

    [Fact]
    public void Attach_past_the_interop_timeout_is_retried_on_the_next_render()
    {
        var script = Context.JSInterop.SetupModule(Script);
        script.SetupVoid("attach", _ => true).SetException(new TaskCanceledException());

        var page = RenderDay();
        page.WaitForAssertion(() => Assert.NotEmpty(script.Invocations["attach"]));
        var before = script.Invocations["attach"].Count;

        page.Render();

        // More, not exactly one more: OnParametersSetAsync awaits the reload of the days, so the page renders once when it yields
        // and once when it completes, and each render retries.
        page.WaitForAssertion(() => Assert.True(script.Invocations["attach"].Count > before));
    }

    [Fact]
    public async Task Failed_dispose_does_not_throw()
    {
        var script = Context.JSInterop.SetupModule(Script);
        script.SetupVoid("attach", _ => true).SetVoidResult();
        script.SetupVoid("dispose", _ => true).SetException(new JSException("script error"));
        var page = RenderDay();
        page.WaitForAssertion(() => Assert.Single(script.Invocations["attach"]));

        await Context.DisposeComponentsAsync();

        Assert.Single(script.Invocations["dispose"]);
    }

    [Fact]
    public async Task Failed_detach_does_not_throw()
    {
        var script = Context.JSInterop.SetupModule(Script);
        script.SetupVoid("attach", _ => true).SetVoidResult();
        script.SetupVoid("detach", _ => true).SetException(new JSException("script error"));
        var page = RenderDay();
        page.WaitForAssertion(() => Assert.Single(script.Invocations["attach"]));

        // bUnit rethrows an exception of the render cycle, so the empty day showing up shows that the failure was caught.
        // Sunday: the resource is closed, so the grid disappears and the script is detached.
        await page.InvokeAsync(() => ShowDay(Monday.AddDays(-1)));

        page.WaitForElement("[data-testid='calendar-empty']", Load);
        page.WaitForAssertion(() => Assert.Single(script.Invocations["detach"]));
    }

    [Fact]
    public void Failed_import_is_tried_again_on_the_next_call()
    {
        var js = new FailingImport(Context.JSInterop.JSRuntime);
        Context.Services.AddSingleton<IJSRuntime>(js);

        var page = RenderDay();
        page.WaitForAssertion(() => Assert.True(js.Imports > 0));
        var before = js.Imports;

        page.Render();

        // More, not exactly one more: see Failed_attach_is_retried_on_the_next_render.
        page.WaitForAssertion(() => Assert.True(js.Imports > before));
    }

    [Fact]
    public void Failed_reading_of_the_stored_view_shows_the_day_view()
    {
        Context.JSInterop.SetupModule(Script).Setup<string>("preferredView", _ => true).SetException(new JSException("script error"));
        Navigation.NavigateTo("calendar");

        var page = RenderPage<BookingCalendar>();

        page.WaitForAssertion(() => Assert.Contains("view=day", Navigation.Uri), Load);
    }

    [Fact]
    public void Closed_circuit_while_reading_the_stored_view_does_not_throw()
    {
        var script = Context.JSInterop.SetupModule(Script);
        script.Setup<string>("preferredView", _ => true).SetException(new JSDisconnectedException("closed"));
        Navigation.NavigateTo("calendar");

        var page = RenderPage<BookingCalendar>();

        page.WaitForAssertion(() => Assert.Single(script.Invocations["preferredView"]), Load);
        Assert.EndsWith("/calendar", Navigation.Uri);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Failed_storing_of_the_view_still_switches_the_view(bool disconnected)
    {
        var script = Context.JSInterop.SetupModule(Script);
        script.SetupVoid("storeView", _ => true)
            .SetException<Exception>(disconnected ? new JSDisconnectedException("closed") : new JSException("script error"));
        var page = RenderDay();

        var week = page.FindAll("[data-testid='calendar-view'] .mud-toggle-item").Single(e => e.TextContent.Trim() == "Week");
        await page.InvokeAsync(() => week.ClickAsync(new MouseEventArgs()));

        page.WaitForAssertion(() => Assert.Single(script.Invocations["storeView"]));
        Assert.Contains("view=week", Navigation.Uri);
    }

    /// <summary>bUnit's interop, except that importing a module fails like a script that cannot be loaded.</summary>
    private sealed class FailingImport(IJSRuntime inner) : IJSRuntime
    {
        public int Imports { get; private set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (identifier != "import")
            {
                return inner.InvokeAsync<TValue>(identifier, cancellationToken, args);
            }

            Imports++;
            return ValueTask.FromException<TValue>(new JSException("load error"));
        }
    }
}
