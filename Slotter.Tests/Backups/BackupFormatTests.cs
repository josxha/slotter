using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Slotter.Backups;
using Slotter.Tests.Authorization;
using Slotter.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Slotter.Tests.Backups;

public sealed class BackupFormatTests
{
    private static async IAsyncEnumerable<BackupRecord> Records(BackupSection section)
    {
        await Task.CompletedTask;
        yield return new BackupRecord("AspNetRoles", new JsonObject { ["Id"] = "r1", ["Name"] = section.ToString() });
    }

    private static async Task<MemoryStream> ArchiveAsync(int version = BackupFormat.CurrentVersion)
    {
        var stream = new MemoryStream();
        await BackupFormat.WriteAsync(stream, Records, [BackupSection.Roles], infos =>
            new BackupManifest(version, "1.0.0", Guid.NewGuid(), new DateTime(2030, 1, 14, 8, 0, 0, DateTimeKind.Utc), BackupKind.OneTime, false, infos), default);
        stream.Position = 0;
        return stream;
    }

    [Fact]
    public async Task Round_trip_keeps_manifest_and_records()
    {
        var stream = await ArchiveAsync();
        var manifest = await BackupFormat.VerifyAsync(stream, default);
        Assert.Equal(1, Assert.Single(manifest.Sections).Records);
        stream.Position = 0;
        var records = await BackupFormat.ReadAsync(stream, [BackupSection.Roles], default).ToListAsync();
        Assert.Equal("Roles", Assert.Single(records).Record.Row["Name"]!.GetValue<string>());
    }

    [Fact]
    public async Task Changed_section_is_reported_as_damaged()
    {
        var stream = await ArchiveAsync();
        var copy = new MemoryStream();
        await using (var source = await ZipArchive.CreateAsync(stream, ZipArchiveMode.Read, true, null, default))
        await using (var target = await ZipArchive.CreateAsync(copy, ZipArchiveMode.Create, true, null, default))
        {
            foreach (var entry in source.Entries)
            {
                using var reader = new StreamReader(await entry.OpenAsync());
                var text = await reader.ReadToEndAsync();
                await using var writer = new StreamWriter(await target.CreateEntry(entry.FullName).OpenAsync(), Encoding.UTF8);
                await writer.WriteAsync(entry.FullName.StartsWith("sections/") ? text.Replace("Roles", "Hacked") : text);
            }
        }

        copy.Position = 0;
        var e = await Assert.ThrowsAsync<BackupFormatException>(() => BackupFormat.VerifyAsync(copy, default));
        Assert.Equal(BackupProblem.Damaged, e.Problem);
        Assert.Equal("The backup file is damaged.", e.Message);
    }

    [Fact]
    public async Task Not_a_zip_file_is_damaged()
    {
        var e = await Assert.ThrowsAsync<BackupFormatException>(() => BackupFormat.VerifyAsync(new MemoryStream("hello"u8.ToArray()), default));
        Assert.Equal(BackupProblem.Damaged, e.Problem);
    }

    [Fact]
    public async Task Newer_format_is_rejected_with_both_versions()
    {
        var e = await Assert.ThrowsAsync<BackupFormatException>(async () => await BackupFormat.VerifyAsync(await ArchiveAsync(BackupFormat.CurrentVersion + 1), default));
        Assert.Equal(BackupProblem.NewerFormat, e.Problem);
        Assert.Contains($"{BackupFormat.CurrentVersion + 1}", e.Message);
        Assert.Contains($"supported version {BackupFormat.CurrentVersion}", e.Message);
    }

    [Fact]
    public void Every_table_of_the_model_belongs_to_a_section()
    {
        using var fixture = new AccessControlFixture();
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(BackupModel.UncoveredTables(db.Model));
        var model = BackupModel.From(db.Model);
        Assert.Contains(model.Ordered, t => t.Name == "Bookings");
        // Referenced tables come first.
        var order = model.Ordered.Select(t => t.Name).ToList();
        Assert.True(order.IndexOf("Resources") < order.IndexOf("Bookings"));
        Assert.True(order.IndexOf("AspNetRoles") < order.IndexOf("AspNetUserRoles"));
    }

    /// <summary>
    /// The exported columns of format version <see cref="BackupFormat.CurrentVersion"/>. When this test fails, the backup format changed:
    /// raise <see cref="BackupFormat.CurrentVersion"/>, add an <see cref="IBackupUpgrade"/> from the old version and update the expected file.
    /// </summary>
    [Fact]
    public void Exported_columns_match_the_format_version()
    {
        using var fixture = new AccessControlFixture();
        using var scope = fixture.Services.CreateScope();
        var model = BackupModel.From(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Model);
        var actual = new JsonObject();
        foreach (var table in model.Ordered.DistinctBy(t => t.Name).OrderBy(t => t.Name, StringComparer.Ordinal))
        {
            actual[table.Name] = new JsonArray(table.Columns.Order(StringComparer.Ordinal).Select(c => (JsonNode)c).ToArray());
        }

        var path = Path.Combine(AppContext.BaseDirectory, "Backups", $"backup-format-v{BackupFormat.CurrentVersion}.json");
        var expected = JsonNode.Parse(File.ReadAllText(path));
        Assert.True(JsonNode.DeepEquals(expected, actual),
            $"Exported columns changed. Raise BackupFormat.CurrentVersion, add an upgrade step and update {Path.GetFileName(path)}:\n" +
            actual.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    [Fact]
    public void Dependencies_are_added_and_reported()
    {
        Assert.Equal([BackupSection.Roles, BackupSection.Users, BackupSection.Resources, BackupSection.Bookings],
            BackupCatalog.WithDependencies([BackupSection.Bookings]));
        var required = BackupCatalog.RequiredBy([BackupSection.Bookings]);
        Assert.Equal([BackupSection.Bookings], required[BackupSection.Users]);
        Assert.False(required.ContainsKey(BackupSection.Bookings));
    }
}
