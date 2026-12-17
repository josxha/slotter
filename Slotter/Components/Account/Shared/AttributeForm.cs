using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.Localization;
using Slotter.Components.Pages.Users;
using Slotter.Resources;
using Slotter.Users;

namespace Slotter.Components.Account.Shared;

/// <summary>Posted value of one <see cref="AttributeInput"/>.</summary>
public sealed class AttributeFormValue
{
    public string? Value { get; set; }
}

/// <summary>
/// Attribute inputs on static forms. Only editable attributes get an input, and <c>values[i]</c> belongs to <c>definitions[i]</c>.
/// Indices must have no gaps: form mapping stops at the first missing index.
/// </summary>
public static class AttributeForm
{
    /// <summary>
    /// <paramref name="values"/> padded to <paramref name="count"/> entries. Form mapping sets the list to null when a post has no
    /// attribute fields (e.g. no attributes are configured), so a new list is returned in that case.
    /// </summary>
    public static List<AttributeFormValue> EnsureCount(List<AttributeFormValue>? values, int count)
    {
        values ??= [];
        while (values.Count < count)
        {
            values.Add(new AttributeFormValue());
        }

        return values;
    }

    public static Dictionary<string, string?> ToDictionary(IReadOnlyList<UserAttributeDefinition> definitions, List<AttributeFormValue> values) =>
        definitions.Select((d, i) => (d.Key, values[i].Value)).ToDictionary(x => x.Key, x => x.Value);

    /// <summary>Shows attribute issues at their inputs; issues of other fields are ignored.</summary>
    public static void ShowIssues(EditContext context, ValidationMessageStore messages, IReadOnlyList<UserAttributeDefinition> definitions,
        List<AttributeFormValue> values, IEnumerable<UserIssue> issues, IStringLocalizer<AppStrings> l)
    {
        messages.Clear();
        foreach (var issue in issues)
        {
            var index = definitions.Select(d => UserFields.Attribute(d.Key)).ToList().IndexOf(issue.Field ?? "");
            if (index >= 0)
            {
                var item = values[index];
                messages.Add(() => item.Value!, UserText.Issue(issue, l));
            }
        }

        context.NotifyValidationStateChanged();
    }
}
