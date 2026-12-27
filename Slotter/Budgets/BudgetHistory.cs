using System.Globalization;
using Slotter.History;

namespace Slotter.Budgets;

/// <summary>
/// Field values of a budget as culture-independent lines for the history (see <see cref="FieldHistory"/>). Owner and members are user
/// ids (account deletion leaves no name); members are sorted; budget with 2 decimals; period as two <c>yyyy-MM-dd</c> lines.
/// </summary>
public static class BudgetHistory
{
    public const string Name = "Name";
    public const string Description = "Description";
    public const string Owner = "Owner";
    public const string Members = "Members";
    public const string Amount = "Amount";
    public const string Period = "Period";
    public const string MayOverdraw = "MayOverdraw";
    public const string PurposeMode = "PurposeMode";

    public const string DayFormat = "yyyy-MM-dd";

    /// <summary>Fields compared on change, in display order.</summary>
    public static readonly IReadOnlyList<string> Fields = [Name, Description, Owner, Members, Amount, Period, PurposeMode, MayOverdraw];

    public static Dictionary<string, List<string>> Snapshot(Budget budget) => new()
    {
        [Name] = [budget.Name],
        [Description] = FieldHistory.Lines(budget.Description),
        [Owner] = budget.OwnerId is { Length: > 0 } owner ? [owner] : [],
        [Members] = budget.Members.Select(m => m.UserId).Order(StringComparer.Ordinal).ToList(),
        [Amount] = [budget.Amount.ToString("0.00", CultureInfo.InvariantCulture)],
        [Period] = [budget.FirstDay.ToString(DayFormat, CultureInfo.InvariantCulture), budget.LastDay.ToString(DayFormat, CultureInfo.InvariantCulture)],
        [PurposeMode] = [budget.PurposeMode.ToString()],
        [MayOverdraw] = [budget.MayOverdraw ? "true" : "false"],
    };

    public static List<BudgetFieldChange> Compare(Dictionary<string, List<string>> before, Dictionary<string, List<string>> after) =>
        FieldHistory.Compare(Fields, before, after, (f, b, a) => new BudgetFieldChange(f, b, a));
}
