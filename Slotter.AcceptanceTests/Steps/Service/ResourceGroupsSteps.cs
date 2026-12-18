using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Bookables;
using Slotter.EventLog;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>Resource groups through <see cref="ResourceGroupService"/>; see <see cref="CatalogSteps"/> for the defaults.</summary>
[Binding]
[Scope(Feature = "resource-groups")]
public sealed class ResourceGroupsSteps(SlotterDriver driver, CatalogSteps catalog)
{
    private List<ResourceGroupSummary>? _list;

    private async Task<ResourceResult> SaveAsync(string name)
    {
        var actor = await catalog.ActorAsync();
        return catalog.Result = await driver.WithAsync<ResourceGroupService, ResourceResult>(s => s.SaveAsync(actor, new ResourceGroup { Name = name }));
    }

    private async Task<List<ResourceGroupSummary>> AllAsync() =>
        await driver.WithAsync<ResourceGroupService, List<ResourceGroupSummary>>(s => s.GetAllAsync());

    private async Task<ResourceGroupSummary?> FindAsync(string name) => (await AllAsync()).SingleOrDefault(g => g.Name == name);

    private async Task SaveResourceAsync(string name, string? group)
    {
        var resource = await catalog.NewResourceAsync(name);
        resource.GroupId = group is null ? null : await driver.GroupAsync(group);
        await catalog.SaveResourceAsync(resource);
    }

    [When(@"^an authorized user saves the group ""([^""]+)""$")]
    public Task SavesGroup(string name) => SaveAsync(name);

    [Then(@"^the group ""([^""]+)"" exists$")]
    public async Task Exists(string name)
    {
        catalog.ExpectSaved();
        Assert.NotNull(await FindAsync(name));
    }

    [Given(@"^a group ""([^""]+)""$")]
    public Task AGroup(string name) => driver.GroupAsync(name);

    [When(@"^a group ""([^""]+)"" is saved$")]
    public Task GroupSaved(string name) => SaveAsync(name);

    [Then(@"^the save is rejected with the message that the name is already used$")]
    public async Task Duplicate()
    {
        catalog.ExpectRejected(ResourceIssueCodes.NameDuplicate, ResourceFields.Name);
        Assert.Single(await AllAsync());
    }

    [When(@"^""([^""]+)"" is saved with group ""([^""]+)""$")]
    public Task SavedWithGroup(string resource, string group) => SaveResourceAsync(resource, group);

    [When(@"^""([^""]+)"" is saved without a group$")]
    public Task SavedWithoutGroup(string resource) => SaveResourceAsync(resource, null);

    [Then(@"^""([^""]+)"" belongs to ""([^""]+)""$")]
    public async Task BelongsTo(string resource, string group)
    {
        catalog.ExpectSaved();
        Assert.Equal(await driver.GroupAsync(group), (await catalog.LoadResourceAsync(resource)).GroupId);
    }

    [Then(@"^""([^""]+)"" belongs to no group$")]
    public async Task NoGroup(string resource)
    {
        catalog.ExpectSaved();
        Assert.Null((await catalog.LoadResourceAsync(resource)).GroupId);
    }

    [Given(@"^the group ""([^""]+)"" without resources$")]
    public Task Unused(string name) => driver.GroupAsync(name);

    private async Task DeleteAsync(string name)
    {
        var actor = await catalog.ActorAsync();
        var id = await driver.GroupAsync(name);
        catalog.Result = await driver.WithAsync<ResourceGroupService, ResourceResult>(s => s.DeleteAsync(actor, id));
    }

    [When(@"^the user deletes it and confirms$")]
    public Task DeletesIt() => DeleteAsync("Old machines");

    [Then(@"^the group no longer exists$")]
    public async Task Gone()
    {
        catalog.ExpectSaved();
        Assert.Empty(await AllAsync());
    }

    [Given(@"^""([^""]+)"" belongs to ""([^""]+)""$")]
    public async Task InGroup(string resource, string group)
    {
        var id = await driver.GroupAsync(group);
        await driver.CreateResourceAsync(resource, configure: r => r.GroupId = id);
    }

    [When(@"^the user deletes ""([^""]+)""$")]
    public Task Deletes(string group) => DeleteAsync(group);

    [Then(@"^the deletion is rejected with the message that ""([^""]+)"" belongs to it$")]
    public async Task InUse(string resource)
    {
        catalog.ExpectRejected(ResourceIssueCodes.GroupInUse, arg: resource);
        Assert.NotNull(await FindAsync("3D printing"));
    }

    [When(@"^a user creates ""([^""]+)""$")]
    public async Task Creates(string name) => catalog.ExpectSaved(await SaveAsync(name));

    [Then(@"^the event log contains an entry naming the user and ""([^""]+)""$")]
    public Task Logged(string name) => catalog.ExpectLoggedAsync(EventTypes.Resources.GroupCreated, name);

    [Given(@"^""([^""]+)"" with (\d+) resources? and ""([^""]+)"" with (\d+) resources?$")]
    public async Task Groups(string first, int firstCount, string second, int secondCount)
    {
        foreach (var (group, count) in new[] { (first, firstCount), (second, secondCount) })
        {
            var id = await driver.GroupAsync(group);
            for (var i = 1; i <= count; i++)
            {
                await driver.CreateResourceAsync($"{group} {i}", configure: r => r.GroupId = id);
            }
        }
    }

    [When(@"^an authorized user opens `/resource-groups`$")]
    public async Task Opens() => _list = await AllAsync();

    [Then(@"^""([^""]+)"" \((\d+)\) is listed before ""([^""]+)"" \((\d+)\)$")]
    public void ListedBefore(string first, int firstCount, string second, int secondCount) =>
        Assert.Equal([(first, firstCount), (second, secondCount)], _list!.Select(g => (g.Name, g.ResourceCount)));
}
