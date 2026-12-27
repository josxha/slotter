using System.Globalization;
using Slotter.History;

namespace Slotter.Projects;

/// <summary>
/// Field values of a project as culture-independent lines for the history (see <see cref="FieldHistory"/>). Owner and members are user
/// ids (account deletion leaves no name); members are sorted; budget with 2 decimals; period as two <c>yyyy-MM-dd</c> lines.
/// </summary>
public static class ProjectHistory
{
    public const string Name = "Name";
    public const string Description = "Description";
    public const string Owner = "Owner";
    public const string Members = "Members";
    public const string Budget = "Budget";
    public const string Period = "Period";
    public const string MayOverdraw = "MayOverdraw";
    public const string PurposeMode = "PurposeMode";

    public const string DayFormat = "yyyy-MM-dd";

    /// <summary>Fields compared on change, in display order.</summary>
    public static readonly IReadOnlyList<string> Fields = [Name, Description, Owner, Members, Budget, Period, PurposeMode, MayOverdraw];

    public static Dictionary<string, List<string>> Snapshot(Project project) => new()
    {
        [Name] = [project.Name],
        [Description] = FieldHistory.Lines(project.Description),
        [Owner] = project.OwnerId is { Length: > 0 } owner ? [owner] : [],
        [Members] = project.Members.Select(m => m.UserId).Order(StringComparer.Ordinal).ToList(),
        [Budget] = [project.Budget.ToString("0.00", CultureInfo.InvariantCulture)],
        [Period] = [project.FirstDay.ToString(DayFormat, CultureInfo.InvariantCulture), project.LastDay.ToString(DayFormat, CultureInfo.InvariantCulture)],
        [PurposeMode] = [project.PurposeMode.ToString()],
        [MayOverdraw] = [project.MayOverdraw ? "true" : "false"],
    };

    public static List<ProjectFieldChange> Compare(Dictionary<string, List<string>> before, Dictionary<string, List<string>> after) =>
        FieldHistory.Compare(Fields, before, after, (f, b, a) => new ProjectFieldChange(f, b, a));
}
