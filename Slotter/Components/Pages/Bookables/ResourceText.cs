using System.Globalization;
using Microsoft.Extensions.Localization;
using Slotter.Bookables;
using Slotter.Resources;

namespace Slotter.Components.Pages.Bookables;

/// <summary>Formatting helpers for the resource pages.</summary>
public static class ResourceText
{
    /// <summary>Price in euros, formatted with the current culture (e.g. "1,50 €" in German).</summary>
    public static string Price(decimal value)
    {
        var format = (NumberFormatInfo)CultureInfo.CurrentCulture.NumberFormat.Clone();
        format.CurrencySymbol = "€";
        return value.ToString("C2", format);
    }

    public static string Issue(ResourceIssue issue, IStringLocalizer<AppStrings> l) => l[$"Res_Err_{issue.Code}", issue.Args];

    public static string EndRule(EndRule rule, IStringLocalizer<AppStrings> l) => l[$"Res_EndRule_{rule}"];

    public static string EndRuleHelp(EndRule rule, IStringLocalizer<AppStrings> l) => l[$"Res_EndRule_{rule}_Help"];

    public static string PriceMode(MaterialPriceMode mode, IStringLocalizer<AppStrings> l) => l[$"Res_PriceMode_{mode}"];

    public static string Access(ResourceSummary resource, IStringLocalizer<AppStrings> l) =>
        resource.BookableByAll ? l["Res_Access_All"] : string.Join(", ", resource.AccessRoles);
}
