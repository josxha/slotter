using System.Globalization;
using Microsoft.Extensions.Localization;
using Slotter.Resources;
using Slotter.Wiki;

namespace Slotter.Components.Pages.Wiki;

/// <summary>Texts of the wiki pages.</summary>
public static class WikiText
{
    public static string Issue(WikiIssue issue, IStringLocalizer<AppStrings> l) =>
        issue switch
        {
            { Code: WikiIssueCode.HasChildren, Count: 1 } => l["Wiki_Issue_HasChild"],
            { Code: WikiIssueCode.HasChildren } => l["Wiki_Issue_HasChildren", issue.Count],
            _ => l[$"Wiki_Issue_{issue.Code}"],
        };

    public static string Author(string? name, IStringLocalizer<AppStrings> l) => name ?? l["Wiki_DeletedUser"];

    public static string Time(DateTime local) => local.ToString("g", CultureInfo.CurrentCulture);

    public static string Href(string address) => $"wiki/{address}";
}
