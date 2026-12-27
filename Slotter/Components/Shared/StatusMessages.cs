using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using MudBlazor;

namespace Slotter.Components.Shared;

/// <summary>One result of an action, shown in a <see cref="StatusArea"/>.</summary>
public sealed record StatusMessage(string Text, Severity Severity)
{
    public static StatusMessage Success(string text) => new(text, Severity.Success);

    public static StatusMessage Warning(string text) => new(text, Severity.Warning);

    public static StatusMessage Error(string text) => new(text, Severity.Error);

    /// <summary>Set by <see cref="StatusMessages"/>; new for every shown set, so areas replace and announce a repeated text again.</summary>
    internal int Id { get; init; }
}

/// <summary>
/// Results of actions for the interactive pages of one circuit (app-layout "Status messages"). Holds one set of messages and the
/// area it targets; a new set replaces the previous one. A set stays until it is dismissed or the location changes;
/// <see cref="ShowOnNextPage"/> keeps it for the navigation that follows, e.g. back to the list after a save.
/// </summary>
public sealed class StatusMessages : IDisposable
{
    /// <summary>Area below the page title, rendered by each page; also shows sets whose target area is not rendered.</summary>
    public const string PageArea = "page";

    /// <summary>Area above the page content in <c>MainLayout</c>; shows a set only if neither its target area nor a page area is rendered.</summary>
    public const string LayoutArea = "layout";

    /// <summary>Area directly above the buttons of a form.</summary>
    public const string FormArea = "form";

    /// <summary>Area directly above the booking calendar grid.</summary>
    public const string CalendarArea = "calendar";

    private readonly NavigationManager navigation;
    private readonly Dictionary<string, int> rendered = [];
    private int nextId;
    private bool keepOnNavigation;
    private string? path;

    public StatusMessages(NavigationManager navigation)
    {
        this.navigation = navigation;
        navigation.LocationChanged += OnLocationChanged;
    }

    /// <summary>The shown messages, in the order they were given.</summary>
    public IReadOnlyList<StatusMessage> Messages { get; private set; } = [];

    /// <summary>The area <see cref="Messages"/> target.</summary>
    public string Area { get; private set; } = PageArea;

    /// <summary>Raised when the messages change; areas render again.</summary>
    public event Action? Changed;

    /// <summary>Shows the results of one action in <paramref name="area"/> on the current page, replacing earlier messages.</summary>
    public void Show(string area, params IEnumerable<StatusMessage> messages) => Set(area, messages, keep: false);

    /// <summary>Shows the results of one action in the page area of the page the following navigation opens.</summary>
    public void ShowOnNextPage(params IEnumerable<StatusMessage> messages) => Set(PageArea, messages, keep: true);

    /// <summary>Removes the messages if they target <paramref name="area"/>, e.g. when the calendar shows another day.</summary>
    public void Clear(string area)
    {
        if (Area == area && Messages.Count > 0)
        {
            Messages = [];
            Changed?.Invoke();
        }
    }

    /// <summary>Removes <paramref name="message"/>, e.g. when the user dismisses it.</summary>
    public void Dismiss(StatusMessage message)
    {
        var rest = Messages.Where(m => m != message).ToList();
        if (rest.Count == Messages.Count)
        {
            return;
        }

        Messages = rest;
        Changed?.Invoke();
    }

    /// <summary>
    /// Messages that <paramref name="area"/> shows: its own; for the page area those of an area that is not rendered; for the layout
    /// area those that no rendered area shows. A set kept for the next page shows nowhere until that page opens, so the page being
    /// left neither shows nor announces it.
    /// </summary>
    public IReadOnlyList<StatusMessage> For(string area) => area switch
    {
        _ when keepOnNavigation => [],
        _ when area == Area => Messages,
        PageArea when !rendered.ContainsKey(Area) => Messages,
        LayoutArea when !rendered.ContainsKey(Area) && !rendered.ContainsKey(PageArea) => Messages,
        _ => [],
    };

    /// <summary>Called by a <see cref="StatusArea"/> while it is rendered.</summary>
    internal void Register(string area)
    {
        rendered[area] = rendered.GetValueOrDefault(area) + 1;
        Changed?.Invoke();
    }

    /// <summary>Called by a <see cref="StatusArea"/> when it is removed.</summary>
    internal void Unregister(string area)
    {
        if (rendered.GetValueOrDefault(area) <= 1)
        {
            rendered.Remove(area);
        }
        else
        {
            rendered[area]--;
        }

        Changed?.Invoke();
    }

    private void Set(string area, IEnumerable<StatusMessage> messages, bool keep)
    {
        Messages = messages.Select(m => m with { Id = ++nextId }).ToList();
        Area = area;
        keepOnNavigation = keep;
        path ??= PathOf(navigation.Uri);
        Changed?.Invoke();
    }

    /// <summary>
    /// Another page clears the messages. A change of the query only (calendar day, list filters, a page rewriting its own URL)
    /// stays on the same page and keeps them.
    /// </summary>
    private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        var next = PathOf(e.Location);
        var samePage = next == path;
        path = next;
        if (keepOnNavigation)
        {
            // The router may render the new page before this handler runs; its areas render again to show the set.
            keepOnNavigation = false;
            Changed?.Invoke();
            return;
        }

        if (samePage)
        {
            return;
        }

        if (Messages.Count == 0)
        {
            return;
        }

        Messages = [];
        Changed?.Invoke();
    }

    private string PathOf(string uri) => navigation.ToBaseRelativePath(uri).Split('?', '#')[0].TrimEnd('/').ToLowerInvariant();

    public void Dispose() => navigation.LocationChanged -= OnLocationChanged;
}
