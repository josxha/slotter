using System.Security.Claims;
using Slotter.Bookables;

namespace Slotter.Tests.Bookables;

/// <summary>
/// Resources with several instances in tests: a set with that many members. Tests configure <see cref="Resource.Instances"/> as before;
/// <see cref="SaveAsync"/> turns a count above 1 into members named "&lt;set&gt; 1" … "&lt;set&gt; n".
/// </summary>
internal static class TestSets
{
    /// <summary>Saves <paramref name="resource"/>; with more than one instance as a set with that many members.</summary>
    public static async Task<ResourceResult> SaveAsync(ResourceService service, ClaimsPrincipal actor, Resource resource)
    {
        var instances = resource.Instances;
        if (instances > 1)
        {
            resource.Kind = ResourceKind.Set;
        }

        var result = await service.SaveAsync(actor, resource);
        if (!result.Succeeded || instances <= 1)
        {
            return result;
        }

        await AddMembersAsync(service, actor, result.Id!.Value, resource.Name, instances);
        return result;
    }

    /// <summary>Adds <paramref name="count"/> members "&lt;name&gt; 1" … to the set <paramref name="setId"/>.</summary>
    public static async Task AddMembersAsync(ResourceService service, ClaimsPrincipal actor, int setId, string name, int count, int from = 1)
    {
        for (var i = from; i < from + count; i++)
        {
            var member = await service.SaveAsync(actor, new Resource { Name = $"{name} {i}", Kind = ResourceKind.Member, SetId = setId });
            Assert.True(member.Succeeded, string.Join(", ", member.Errors.Select(e => e.Code)));
        }
    }
}
