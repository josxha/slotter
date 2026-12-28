using System.Globalization;
using Microsoft.Extensions.Localization;
using Slotter.Bookings;
using Slotter.Projects;
using Slotter.Resources;

namespace Slotter.Components.Pages.Projects;

/// <summary>Texts and links of the project pages.</summary>
public static class ProjectText
{
    public static string Issue(ProjectIssue issue, IStringLocalizer<AppStrings> l) => l[$"Project_Issue_{issue.Code}"];

    public static string Author(string? name, IStringLocalizer<AppStrings> l) => name ?? l["Project_Anonymous"];

    public static string Members(IReadOnlyList<BookingPerson> members, IStringLocalizer<AppStrings> l) =>
        members.Count == 0 ? l["Project_NoMembers"] : string.Join(", ", members.Select(m => m.Display));

    public static string Href(int id) => $"projects/{id.ToString(CultureInfo.InvariantCulture)}";
}
