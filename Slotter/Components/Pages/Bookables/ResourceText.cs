using Microsoft.Extensions.Localization;
using Slotter.Bookables;
using Slotter.Configuration;
using Slotter.Resources;
using Slotter.Time;

namespace Slotter.Components.Pages.Bookables;

/// <summary>Formatting helpers for the resource pages.</summary>
public static class ResourceText
{
    public static string Issue(ResourceIssue issue, IStringLocalizer<AppStrings> l) =>
        l[$"Res_Err_{issue.Code}", issue.Args.Select(a => a switch
        {
            TimeSpan t => Duration((int)t.TotalMinutes, l),
            PeriodArg p => global::Slotter.BlockedTimes.BlockedTimeFormat.Period(p.Start, p.End, l),
            _ => a,
        }).ToArray()];

    /// <summary><paramref name="minutes"/> in the largest dividing unit, e.g. "1 day" or "90 minutes".</summary>
    public static string Duration(int minutes, IStringLocalizer<AppStrings> l)
    {
        var (value, unit) = TimeUnits.Split(minutes);
        return l[$"Duration_{unit}_{(value == 1 ? "One" : "Other")}", value];
    }

    public static string EndRule(EndRule rule, IStringLocalizer<AppStrings> l) => l[$"Res_EndRule_{rule}"];

    public static string EndRuleHelp(EndRule rule, IStringLocalizer<AppStrings> l) => l[$"Res_EndRule_{rule}_Help"];

    public static string PriceMode(PriceMode mode, IStringLocalizer<AppStrings> l) => l[$"Res_PriceMode_{mode}"];

    public static string Access(ResourceSummary resource, IStringLocalizer<AppStrings> l) =>
        resource.BookableByAll ? l["Res_Access_All"] : string.Join(", ", resource.AccessRoles);

    public static string Access(ResourceOptionValueSummary value, IStringLocalizer<AppStrings> l) =>
        value.UsableByAll ? l["Res_Access_All"] : string.Join(", ", value.Roles);

    /// <summary>The booking rules a value sets, e.g. "slot length 1 day", "minimum 2 days", the end rule.</summary>
    public static IEnumerable<string> BookingRules(ResourceOptionValueSummary value, IStringLocalizer<AppStrings> l)
    {
        if (value.SlotMinutes is { } slot)
        {
            yield return l["ResOpt_Rules_Slot", Duration(slot, l)];
        }

        if (value.MinDurationMinutes is { } min)
        {
            yield return l["ResOpt_Rules_Min", Duration(min, l)];
        }

        if (value.EndRule is { } rule)
        {
            yield return EndRule(rule, l);
        }
    }

    /// <summary>
    /// One-line summary of what a value in the option form overrides, e.g. "+€2.00 / hour · slot length 1 day · only Staff",
    /// or "As the resource". <paramref name="roleNames"/> are the names of the selected roles.
    /// </summary>
    public static string ValueSummary(OptionValueRow row, IEnumerable<string> roleNames, string currency, IStringLocalizer<AppStrings> l)
    {
        var value = row.ToValue();
        var parts = new List<string>();
        if (row.OverridesPrice)
        {
            var price = PriceFormat.Format(value.Price, value.PriceUnit, currency, l);
            parts.Add(value.PriceMode == Slotter.Bookables.PriceMode.Replaces ? l["ResOpt_Summary_Replaces", price] : value.Price >= 0 ? $"+{price}" : price);
        }

        if (value.SlotMinutes is { } slot)
        {
            parts.Add(l["ResOpt_Rules_Slot", Duration(slot, l)]);
        }

        if (value.MinDurationMinutes is { } min)
        {
            parts.Add(l["ResOpt_Rules_Min", Duration(min, l)]);
        }

        if (value.EndRule is { } rule)
        {
            parts.Add(EndRule(rule, l));
        }

        if (row.RestrictedToRoles)
        {
            parts.Add(l["ResOpt_RestrictedTo", string.Join(", ", roleNames)]);
        }

        return parts.Count == 0 ? l["ResOpt_Summary_None"] : string.Join(" · ", parts);
    }
}
