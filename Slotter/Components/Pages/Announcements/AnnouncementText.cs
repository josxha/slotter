using System.Globalization;
using Microsoft.Extensions.Localization;
using Slotter.Announcements;
using Slotter.Resources;

namespace Slotter.Components.Pages.Announcements;

/// <summary>Texts of announcements shared by the list, the form and the home page.</summary>
public static class AnnouncementText
{
    public static string Date(DateOnly date) => date.ToString("d", CultureInfo.CurrentCulture);

    public static string Issue(AnnouncementIssue issue, IStringLocalizer<AppStrings> l) => l[$"Ann_Issue_{issue.Code}"];

    public static string Audience(AnnouncementAudience audience, IStringLocalizer<AppStrings> l) => l[$"Ann_Audience_{audience}"];

    public static string Visible(Announcement a, IStringLocalizer<AppStrings> l) => (a.VisibleFrom, a.VisibleUntil) switch
    {
        (null, null) => l["Ann_Visible_Always"],
        ({ } from, null) => l["Ann_Visible_From", Date(from)],
        (null, { } until) => l["Ann_Visible_Until", Date(until)],
        ({ } from, { } until) => l["Ann_Visible_Range", Date(from), Date(until)],
    };
}
