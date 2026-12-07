using MudBlazor;
using Slotter.Users;

namespace Slotter.Components.Pages.Users;

/// <summary>Maps the sorted column of the user list to the server-side sort.</summary>
public static class UserListSort
{
    /// <summary>Sort for <paramref name="definition"/>; user name ascending if none or unknown.</summary>
    public static UserSort From(SortDefinition<UserSummary>? definition)
    {
        var field = definition?.SortBy switch
        {
            nameof(UserSummary.FullName) => UserSortField.Name,
            nameof(UserSummary.Email) => UserSortField.Email,
            nameof(UserSummary.LastActivityAt) => UserSortField.LastActivity,
            _ => UserSortField.UserName,
        };
        return new UserSort(field, definition?.Descending ?? false);
    }
}
