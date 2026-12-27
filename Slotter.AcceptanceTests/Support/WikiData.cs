using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Wiki;

namespace Slotter.AcceptanceTests.Support;

/// <summary>
/// Wiki pages arranged through <see cref="WikiService"/>. Pages are saved by "editor", who holds "Manage wiki", unless a step names
/// another author; named authors get "Manage wiki" as well.
/// </summary>
public sealed class WikiData(SlotterDriver driver)
{
    public const string Editor = "editor";

    /// <summary><paramref name="userName"/> with "Manage wiki" as principal, created unless a step created it.</summary>
    public async Task<ClaimsPrincipal> ManagerAsync(string userName = Editor)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.ManageWiki], act: false);
        }

        return driver.Principal(userName);
    }

    /// <summary><paramref name="userName"/> as principal, created with "Book resources" unless a step created it.</summary>
    public async Task<ClaimsPrincipal> ReaderAsync(string userName)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        }

        return driver.Principal(userName);
    }

    public static ClaimsPrincipal Visitor => new(new ClaimsIdentity());

    public Task<TResult> WithAsync<TResult>(Func<WikiService, Task<TResult>> action) => driver.WithAsync(action);

    /// <summary>Saves <paramref name="page"/> as <paramref name="author"/> and returns the result.</summary>
    public async Task<WikiResult> SaveAsync(WikiPage page, string author = Editor)
    {
        var actor = await ManagerAsync(author);
        return await WithAsync(s => s.SaveAsync(actor, page));
    }

    /// <summary>Creates a page and returns its ID; <paramref name="role"/> restricts it to that role (created if needed).</summary>
    public async Task<int> CreateAsync(string title, string content = "<p>Details follow.</p>", WikiAudience audience = WikiAudience.Everyone,
        string? role = null, string? parent = null, string? address = null, string? resource = null, string author = Editor)
    {
        var page = new WikiPage
        {
            Title = title, Content = content, Address = address ?? "", Audience = role is null ? audience : WikiAudience.Roles,
            ParentId = parent is null ? null : await IdAsync(parent),
        };
        if (role is not null)
        {
            page.Roles.Add(new WikiPageRole { RoleId = await driver.RoleAsync(role) });
        }

        if (resource is not null)
        {
            if (!driver.ResourceNames.Contains(resource))
            {
                await driver.CreateResourceAsync(resource);
            }

            page.Resources.Add(new WikiPageResource { ResourceId = driver.Resource(resource) });
        }

        var result = await SaveAsync(page, author);
        Assert.True(result.Succeeded, $"Page \"{title}\" not saved: {string.Join(", ", result.Errors.Select(e => e.Code))}");
        return await IdAsync(title);
    }

    /// <summary>Changes page <paramref name="title"/> as <paramref name="author"/>.</summary>
    public async Task<WikiResult> ChangeAsync(string title, Action<WikiPage> change, string author = Editor)
    {
        var page = (await EditCopyAsync(title))!;
        change(page);
        return await SaveAsync(page, author);
    }

    /// <summary>The page as the edit form loads it.</summary>
    public async Task<WikiPage?> EditCopyAsync(string title) => await WithAsync(async s => await s.GetForEditAsync(await AddressAsync(title)));

    public async Task<WikiPage> StoredAsync(string title)
    {
        await using var db = await driver.DbAsync();
        return await db.WikiPages.AsNoTracking().SingleAsync(p => p.Title == title);
    }

    public async Task<int> IdAsync(string title) => (await StoredAsync(title)).Id;

    public async Task<string> AddressAsync(string title) => (await StoredAsync(title)).Address;

    /// <summary>Versions of page <paramref name="title"/>, newest first.</summary>
    public async Task<IReadOnlyList<WikiVersionInfo>> VersionsAsync(string title)
    {
        var address = await AddressAsync(title);
        return (await WithAsync(s => s.GetVersionsAsync(address)))!;
    }

    /// <summary>The name the version history shows for <paramref name="userName"/>.</summary>
    public string AuthorName(string userName)
    {
        var user = driver.User(userName);
        return WikiService.AuthorName(user.UserName, user.FirstName, user.LastName);
    }
}
