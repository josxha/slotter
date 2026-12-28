using Microsoft.Extensions.Localization;
using Slotter.Quizzes;
using Slotter.Resources;

namespace Slotter.Components.Pages.Quizzes;

/// <summary>Texts of quiz problems and settings.</summary>
public static class QuizText
{
    public static string Issue(QuizIssue issue, IStringLocalizer<AppStrings> l) => l[$"Quiz_Issue_{issue.Code}", issue.Name ?? ""];

    public static string Type(QuizQuestionType type, IStringLocalizer<AppStrings> l) => l[$"Quiz_Type_{type}"];

    /// <summary>"80 %" in the current culture.</summary>
    public static string Percent(int value) => string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0} %", value);
}
