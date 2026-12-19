using Microsoft.AspNetCore.Mvc;
using Slotter.Authorization;
using Slotter.Backups;

namespace Microsoft.AspNetCore.Routing;

public static class BackupEndpoints
{
    public const string FilesPath = "/backups/files";

    /// <summary>
    /// <c>GET /backups/files/{name}</c> downloads a stored backup; <c>POST</c> with form field <c>password</c> downloads it encrypted,
    /// so the password never appears in a URL.
    /// </summary>
    public static IEndpointConventionBuilder MapBackupEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(FilesPath).RequireAuthorization(Permissions.ManageBackups);
        group.MapGet("/{name}", (string name, HttpContext http, BackupService service) => DownloadAsync(name, null, http, service));
        group.MapPost("/{name}", ([FromRoute] string name, [FromForm] string? password, HttpContext http, BackupService service) =>
            DownloadAsync(name, password, http, service));
        return group;
    }

    private static async Task<IResult> DownloadAsync(string name, string? password, HttpContext http, BackupService service)
    {
        var result = await service.DownloadAsync(http.User, name, password, http.RequestAborted);
        if (!result.Succeeded)
        {
            return result.Problem switch
            {
                BackupProblem.NotFound => Results.NotFound(),
                BackupProblem.NotPermitted => Results.Forbid(),
                _ => Results.BadRequest(result.Problem.ToString()),
            };
        }

        var fileName = BackupService.DownloadName(name, !string.IsNullOrEmpty(password));
        return Results.Stream(output => result.Value!(output, http.RequestAborted), "application/octet-stream", fileName);
    }
}
