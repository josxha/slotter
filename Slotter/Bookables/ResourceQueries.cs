namespace Slotter.Bookables;

public static class ResourceQueries
{
    /// <summary>Resources that can be booked: single resources and sets with members (<see cref="Resource.IsBookable"/>).</summary>
    public static IQueryable<Resource> Bookable(this IQueryable<Resource> resources) =>
        resources.Where(r => r.Kind != ResourceKind.Member && r.Instances > 0);
}
