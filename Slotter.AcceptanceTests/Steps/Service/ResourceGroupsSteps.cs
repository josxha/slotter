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
        var group = await driver.NewGroupAsync(name);
        return catalog.Result = await driver.WithAsync<ResourceGroupService, ResourceResult>(s => s.SaveAsync(actor, group));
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

    [Then(@"^the save is rejected with a message at the group$")]
    public void NoGroup() => catalog.ExpectRejected(ResourceIssueCodes.GroupRequired, ResourceFields.Group);

    // --- Booking defaults ---

    private async Task SaveGroupAsync(Action<ResourceGroup> change)
    {
        var group = await driver.NewGroupAsync("3D printing");
        change(group);
        var actor = await catalog.ActorAsync();
        catalog.Result = await driver.WithAsync<ResourceGroupService, ResourceResult>(s => s.SaveAsync(actor, group));
    }

    [When(@"^an authorized user saves the group ""([^""]+)"" with default schedule ""Lab"" and nothing else$")]
    public async Task SavesWithSchedule(string name)
    {
        var lab = await driver.ScheduleAsync();
        var actor = await catalog.ActorAsync();
        catalog.Result = await driver.WithAsync<ResourceGroupService, ResourceResult>(s =>
            s.SaveAsync(actor, new ResourceGroup { Name = name, DefaultScheduleId = lab }));
    }

    [Then(@"^""([^""]+)"" has price 0\.00 per hour, slot length 30 minutes, cancellation deadline 1440 minutes, no booking horizon, buffers 0, access for all signed-in users and default schedule ""Lab""$")]
    public async Task HasStandardDefaults(string name)
    {
        catalog.ExpectSaved();
        var id = (await FindAsync(name))!.Id;
        var group = (await driver.WithAsync<ResourceGroupService, ResourceGroup?>(s => s.GetAsync(id)))!;
        var d = group.Defaults;
        Assert.Equal((0m, PriceUnit.Hour, 30, (int?)1440, (int?)null, 0, 0, true, (int?)await driver.ScheduleAsync()),
            (d.Price, d.PriceUnit, d.SlotMinutes, d.CancellationDeadlineMinutes, d.BookingHorizonMinutes, d.BufferBeforeMinutes, d.BufferAfterMinutes,
                d.BookableByAll, group.DefaultScheduleId));
        Assert.Null(d.MinDurationMinutes);
        Assert.Equal(EndRule.WithinOpeningHours, d.EndRule);
    }

    [Then(@"^""([^""]+)"" is not lendable and has no late fee$")]
    public async Task NotLendable(string name)
    {
        catalog.ExpectSaved();
        var id = (await FindAsync(name))!.Id;
        var d = (await driver.WithAsync<ResourceGroupService, ResourceGroup?>(s => s.GetAsync(id)))!.Defaults;
        Assert.Equal((false, LateFeeKind.None), (d.Lendable, d.LateFeeKind));
    }

    [When(@"^a group is saved with slot length (\d+) minutes$")]
    public Task SavedWithSlot(int minutes) => SaveGroupAsync(g => g.Defaults.SlotMinutes = minutes);

    [Then(@"^the save is rejected because (\d+) does not divide 1440$")]
    public void SlotRejected(int minutes)
    {
        Assert.NotEqual(0, 1440 % minutes);
        catalog.ExpectRejected(ResourceIssueCodes.SlotLengthInvalid, ResourceFields.SlotMinutes);
    }

    [Given(@"^""([^""]+)"" in group ""([^""]+)"" with slot length (\d+) minutes overrides the minimum duration with (\d+) minutes$")]
    public async Task OverridesMinimum(string resource, string group, int slot, int minimum)
    {
        var id = await driver.GroupAsync(group);
        await ChangeAsync(id, g => g.Defaults.SlotMinutes = slot);
        Assert.True(catalog.Result!.Succeeded);
        await driver.CreateResourceInGroupAsync(resource, id, r => r.MinDurationMinutes = minimum);
    }

    [When(@"^the slot length of ""([^""]+)"" is changed to (\d+) minutes$")]
    public async Task SlotChanged(string group, int minutes) => await ChangeAsync(await driver.GroupAsync(group), g => g.Defaults.SlotMinutes = minutes);

    [Then(@"^the save is rejected with the message that ""([^""]+)"" no longer fits$")]
    public void NoLongerFits(string resource) => catalog.ExpectRejected(ResourceIssueCodes.GroupBreaksResources, arg: resource);

    private async Task ChangeAsync(int id, Action<ResourceGroup> change)
    {
        var group = (await driver.WithAsync<ResourceGroupService, ResourceGroup?>(s => s.GetAsync(id)))!;
        change(group);
        var actor = await catalog.ActorAsync();
        catalog.Result = await driver.WithAsync<ResourceGroupService, ResourceResult>(s => s.SaveAsync(actor, group));
    }

    [When(@"^a group restricted to roles is saved without a role$")]
    public Task RestrictedWithoutRole() => SaveGroupAsync(g => g.Defaults.BookableByAll = false);

    [When(@"^a group is saved without a default schedule$")]
    public Task WithoutSchedule() => SaveGroupAsync(g => g.DefaultScheduleId = null);

    [When(@"^a group is saved with two role schedules for ""(\w+)""$")]
    public async Task TwoRoleSchedules(string role)
    {
        var roleId = driver.HasRole(role) ? driver.RoleId(role) : await driver.CreateRoleAsync(role, []);
        var lab = await driver.ScheduleAsync();
        await SaveGroupAsync(g => g.RoleSchedules =
        [
            new ResourceGroupRoleSchedule { RoleId = roleId, ScheduleId = lab },
            new ResourceGroupRoleSchedule { RoleId = roleId, ScheduleId = lab },
        ]);
    }

    [Then(@"^the save is rejected with a message at the (access setting|schedule)$")]
    public void RejectedAt(string field) => catalog.ExpectRejected(
        field == "schedule" ? ResourceIssueCodes.ScheduleRequired : ResourceIssueCodes.AccessRoleRequired,
        field == "schedule" ? ResourceFields.Schedule : ResourceFields.Access);

    [Then(@"^the save is rejected with the message that the role is used twice$")]
    public void RoleTwice() => catalog.ExpectRejected(ResourceIssueCodes.RoleScheduleDuplicate);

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
                await driver.CreateResourceInGroupAsync($"{group} {i}", id);
            }
        }
    }

    [When(@"^an authorized user opens `/resource-groups`$")]
    public async Task Opens() => _list = await AllAsync();

    [Then(@"^""([^""]+)"" \((\d+)\) is listed before ""([^""]+)"" \((\d+)\)$")]
    public void ListedBefore(string first, int firstCount, string second, int secondCount) =>
        Assert.Equal([(first, firstCount), (second, secondCount)], _list!.Select(g => (g.Name, g.ResourceCount)));
}
