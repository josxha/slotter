using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Backups;
using Microsoft.AspNetCore.Routing;
using Slotter.Tests.Web;

namespace Slotter.Tests.Backups;

/// <summary>Download endpoint and command line of backups.</summary>
public sealed class BackupEndpointTests : IAsyncLifetime
{
    private readonly SlotterWebFactory _app = new();

    /// <summary>The first account becomes administrator; the accounts of the tests come after it.</summary>
    public async Task InitializeAsync() => await _app.CreateUserAsync("admin");

    public async Task DisposeAsync() => await _app.DisposeAsync();

    private BackupService Service(IServiceScope scope) => scope.ServiceProvider.GetRequiredService<BackupService>();

    private async Task<BackupInfo> CreateAsync()
    {
        using var scope = _app.Services.CreateScope();
        var result = await Service(scope).CreateAsSystemAsync(BackupKind.OneTime, [BackupSection.Roles], false, default);
        return result.Value!;
    }

    [Fact]
    public async Task Download_plain_and_encrypted()
    {
        var client = await _app.SignedInClientAsync("manager", Permissions.ManageBackups);
        var backup = await CreateAsync();
        var path = $"{BackupEndpoints.FilesPath}/{backup.FileName}";

        var plain = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, plain.StatusCode);
        Assert.Equal(backup.FileName, plain.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        Assert.False(BackupEncryption.IsEncrypted(new MemoryStream(await plain.Content.ReadAsByteArrayAsync())));

        var encrypted = await client.PostFormAsync(path, null, new() { ["password"] = "a long backup password" }, formPage: "/account/manage");
        Assert.Equal(HttpStatusCode.OK, encrypted.StatusCode);
        Assert.Equal(backup.FileName + ".enc", encrypted.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var bytes = await encrypted.Content.ReadAsByteArrayAsync();
        Assert.True(BackupEncryption.IsEncrypted(new MemoryStream(bytes)));

        // The encrypted file can be uploaded again with its password.
        using var scope = _app.Services.CreateScope();
        Assert.True((await Service(scope).StoreAsync(new MemoryStream(bytes), "a long backup password", default)).Succeeded);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostFormAsync(path, null, new() { ["password"] = "short" }, formPage: "/account/manage")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{BackupEndpoints.FilesPath}/slotter-20300101-000000-one-time.zip")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{BackupEndpoints.FilesPath}/..%2Fappsettings.json")).StatusCode);
    }

    [Fact]
    public async Task Download_needs_manage_backups()
    {
        var client = await _app.SignedInClientAsync("restorer", Permissions.RestoreBackups);
        var backup = await CreateAsync();
        var response = await client.GetAsync($"{BackupEndpoints.FilesPath}/{backup.FileName}");
        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Command_line_backup_and_restore()
    {
        var output = new StringWriter();
        var target = Path.Combine(Path.GetTempPath(), $"slotter-cli-{Guid.NewGuid():N}.zip");
        try
        {
            Assert.Equal(0, await BackupCommands.RunAsync(_app.Services, ["backup", "--sections", "roles,resources", "--output", target], output));
            Assert.True(File.Exists(target));
            Assert.Contains("Backup created", output.ToString());

            Assert.True(await BackupCommands.RunAsync(_app.Services, ["restore", target, "--prefer-backup"], output) == 0, output.ToString());
            Assert.Contains("Restore finished", output.ToString());

            var password = target + ".password";
            await File.WriteAllTextAsync(password, "wrong password\n");
            await File.WriteAllBytesAsync(target, [.. "SLOTTERENC"u8, 1, 1]);
            Assert.Equal(1, await BackupCommands.RunAsync(_app.Services, ["restore", target, "--password-file", password], output));
            Assert.Contains("Restore failed", output.ToString());
            File.Delete(password);

            Assert.Equal(2, await BackupCommands.RunAsync(_app.Services, ["restore"], output));
            Assert.Equal(2, await BackupCommands.RunAsync(_app.Services, ["backup", "--unknown"], output));
            Assert.True(BackupCommands.IsCommand(["restore", "x"]));
            Assert.False(BackupCommands.IsCommand(["--urls", "x"]));
        }
        finally
        {
            File.Delete(target);
        }
    }
}
