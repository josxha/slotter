using System.Globalization;
using System.Text;
using Microsoft.Extensions.Localization;
using Slotter.Authorization;
using Slotter.Resources;
using Slotter.Statistics;

namespace Microsoft.AspNetCore.Routing;

public static class StatisticsEndpoints
{
    public const string ExportPath = "/statistics/export";

    /// <summary><c>GET /statistics/export</c> downloads the counted bookings as CSV; takes the query parameters of the statistics page.</summary>
    public static IEndpointConventionBuilder MapStatisticsEndpoints(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(ExportPath, async (HttpContext http, UsageStatisticsService service, IStringLocalizer<AppStrings> l) =>
        {
            var query = StatisticsUrl.Parse(http.Request.Query.SelectMany(q => q.Value.Select(v => (q.Key, v ?? ""))));
            var culture = CultureInfo.CurrentUICulture;
            var result = await service.ExportAsync(http.User, query, culture, http.RequestAborted);
            if (!result.Succeeded)
            {
                return result.Problem == StatisticsProblem.NotPermitted ? Results.Forbid() : Results.BadRequest(result.Problem.ToString());
            }

            var csv = StatisticsCsv.Write(result.Value!, culture, l);
            // With a byte order mark, so spreadsheet programs read the file as UTF-8.
            return Results.File(Encoding.UTF8.GetBytes("\uFEFF" + csv), "text/csv; charset=utf-8",
                StatisticsCsv.FileName(result.Value!.From, result.Value.To));
        }).RequireAuthorization(Permissions.ViewStatistics);
}
