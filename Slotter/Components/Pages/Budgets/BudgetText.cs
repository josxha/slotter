using Microsoft.Extensions.Localization;
using Slotter.Budgets;

namespace Slotter.Components.Pages.Budgets;

/// <summary>Texts of the budget pages.</summary>
public static class BudgetText
{
    public static string Period(DateOnly first, DateOnly last) => $"{first:d} – {last:d}";

    public static string Problem(BudgetProblem problem, IStringLocalizer l) => l[$"Budget_Problem_{problem.Code}"];

    public static string PurposeMode(BudgetPurposeMode mode, IStringLocalizer l) => l[$"Budget_PurposeMode_{mode}"];

    public static string FieldLabel(string field, IStringLocalizer l) => field switch
    {
        BudgetHistory.Name => l["Budget_Field_Name"],
        BudgetHistory.Description => l["Budget_Field_Description"],
        BudgetHistory.Owner => l["Budget_Field_Owner"],
        BudgetHistory.Members => l["Budget_Field_Members"],
        BudgetHistory.Amount => l["Budget_Field_Amount"],
        BudgetHistory.Period => l["Budget_Field_Period"],
        BudgetHistory.MayOverdraw => l["Budget_Field_MayOverdraw"],
        BudgetHistory.PurposeMode => l["Budget_Field_PurposeMode"],
        _ => field,
    };
}
