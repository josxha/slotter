using Microsoft.Extensions.Localization;
using Slotter.Data;
using Slotter.Resources;
using Slotter.Users;

namespace Slotter.Components.Pages.Users;

/// <summary>Localized texts for user pages.</summary>
public static class UserText
{
    /// <summary>Text of an issue: Identity messages as given, role errors by their resx key, other codes from <c>User_Err_*</c>.</summary>
    public static string Issue(UserIssue issue, IStringLocalizer<AppStrings> l) =>
        issue.Code == UserIssueCodes.Identity && issue.Message is { } message
            ? message.StartsWith("Role_Err_", StringComparison.Ordinal) ? l[message] : message
            : l[$"User_Err_{issue.Code}"];

    public static string LoginMethod(LoginMethod method, IStringLocalizer<AppStrings> l) => l[$"User_LoginMethod_{method}"];
}
