using Microsoft.Extensions.Localization;
using Slotter.Projects;

namespace Slotter.Components.Pages.Projects;

/// <summary>Texts of the project pages.</summary>
public static class ProjectText
{
    public static string Period(DateOnly first, DateOnly last) => $"{first:d} – {last:d}";

    public static string Problem(ProjectProblem problem, IStringLocalizer l) => l[$"Project_Problem_{problem.Code}"];

    public static string PurposeMode(ProjectPurposeMode mode, IStringLocalizer l) => l[$"Project_PurposeMode_{mode}"];

    public static string FieldLabel(string field, IStringLocalizer l) => field switch
    {
        ProjectHistory.Name => l["Project_Field_Name"],
        ProjectHistory.Description => l["Project_Field_Description"],
        ProjectHistory.Owner => l["Project_Field_Owner"],
        ProjectHistory.Members => l["Project_Field_Members"],
        ProjectHistory.Budget => l["Project_Field_Budget"],
        ProjectHistory.Period => l["Project_Field_Period"],
        ProjectHistory.MayOverdraw => l["Project_Field_MayOverdraw"],
        ProjectHistory.PurposeMode => l["Project_Field_PurposeMode"],
        _ => field,
    };
}
