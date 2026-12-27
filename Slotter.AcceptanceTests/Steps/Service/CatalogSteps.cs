using Microsoft.EntityFrameworkCore;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.EventLog;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Shared arrangement of resource options and groups. "an authorized user" and "the user" are "assistant" with "Manage resources";
/// resources are open Monday–Friday 12:00–18:00 and bookable by all unless a step restricts them.
/// </summary>
public sealed class CatalogSteps(SlotterDriver driver, ServiceSteps service)
{
    public const string Assistant = "assistant";

    public ResourceResult? Result { get; set; }

    public async Task<System.Security.Claims.ClaimsPrincipal> ActorAsync()
    {
        if (!driver.HasUser(Assistant))
        {
            await driver.CreateUserAsync(Assistant, [Permissions.ManageResources], act: false);
        }

        return driver.Principal(Assistant);
    }

    /// <summary>A resource in group <see cref="SlotterDriver.DefaultGroup"/> that sets price, slot length, opening hours and access itself.</summary>
    public async Task<Resource> NewResourceAsync(string name) => new()
    {
        Name = name,
        GroupId = await driver.GroupAsync(),
        Price = 5m,
        Instances = 1,
        SlotMinutes = 30,
        DefaultScheduleId = await driver.ScheduleAsync(),
        BookableByAll = true,
    };

    public async Task<ResourceResult> SaveResourceAsync(Resource resource)
    {
        var actor = await ActorAsync();
        return Result = await driver.WithAsync<ResourceService, ResourceResult>(s => s.SaveAsync(actor, resource));
    }

    public void ExpectSaved(ResourceResult? result = null)
    {
        result ??= Result!;
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => $"{e.Code} at {e.Field}")));
    }

    public void ExpectRejected(string code, string? field = null, string? arg = null)
    {
        Assert.False(Result!.Succeeded, "The save succeeded.");
        Assert.Contains(Result.Errors, e => e.Code == code && (field is null || e.Field == field)
            && (arg is null || e.Args.Any(a => a.ToString()!.Contains(arg, StringComparison.Ordinal))));
    }

    /// <summary>The event log has an entry of <paramref name="type"/> by <see cref="Assistant"/> naming <paramref name="name"/>.</summary>
    public async Task ExpectLoggedAsync(string type, string name)
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Type == type);
        Assert.Equal((Assistant, name), (entry.ActorName, entry.SubjectName));
        Assert.Contains(await service.EventLogAsync(), e => e.Contains(Assistant) && e.Contains(name));
    }

    public async Task<Resource> LoadResourceAsync(string name)
    {
        await using var db = await driver.DbAsync();
        return await db.Resources.AsNoTracking().Include(r => r.Options).ThenInclude(o => o.Option!).ThenInclude(o => o.Values)
            .SingleAsync(r => r.Name == name);
    }
}
