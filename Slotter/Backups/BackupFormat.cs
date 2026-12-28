using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Slotter.Backups;

public enum BackupKind
{
    OneTime,
    Scheduled,
    BeforeRestore,
    Uploaded,
}

public sealed record BackupSectionInfo(BackupSection Name, int Records, string Sha256);

/// <summary>Content of <c>manifest.json</c> in a backup archive.</summary>
public sealed record BackupManifest(
    int FormatVersion,
    string SlotterVersion,
    Guid InstanceId,
    DateTime CreatedAt,
    BackupKind Kind,
    bool WithoutSecrets,
    IReadOnlyList<BackupSectionInfo> Sections);

/// <summary>One row of a table as stored in a section file.</summary>
public sealed record BackupRecord(string Table, JsonObject Row);

/// <summary>Raised for files that are not a valid backup; <see cref="Problem"/> says why.</summary>
public sealed class BackupFormatException(BackupProblem problem, string message) : Exception(message)
{
    public BackupProblem Problem { get; } = problem;
}

/// <summary>Turns a backup of an older format version into the current one (one version step).</summary>
public interface IBackupUpgrade
{
    /// <summary>The version this step upgrades from; the result has version <c>FromVersion + 1</c>.</summary>
    int FromVersion { get; }

    /// <summary>Rewrites a record into zero or more records of the next version.</summary>
    IEnumerable<BackupRecord> Upgrade(BackupRecord record);
}

/// <summary>
/// The backup file: a ZIP archive with <c>manifest.json</c> and one <c>sections/&lt;name&gt;.ndjson</c> per section, each line
/// <c>{"table": "...", "row": {...}}</c> with the row's columns. See the operator documentation for the full format.
/// </summary>
public static class BackupFormat
{
    /// <summary>Format of the files this version writes. Raise it, and add an <see cref="IBackupUpgrade"/>, when exported columns change.</summary>
    public const int CurrentVersion = 22;

    public const string ManifestEntry = "manifest.json";

    /// <summary>Upgrade steps, one per older version; new instances on each access, as a step may keep state while one backup is read.</summary>
    public static IReadOnlyList<IBackupUpgrade> Upgrades => [new AddEmailTemplatesUpgrade(), new BackupUpgradeV2(), new AddLegalConfirmationsUpgrade(), new AddOptionValuePositionUpgrade(), new AddEventTemplatesUpgrade(), new AddCalendarFeedTokenUpgrade(), new AddPreferredCultureUpgrade(), new AddContentTranslationsUpgrade(), new SharedBookingFieldsUpgrade(), new RemoveEventTemplateResponsibleUpgrade(), new AddResourceGroupDefaultsUpgrade(), new InternalNamesUpgrade(), new AddBudgetsUpgrade(), new AddEventMinimumParticipantsUpgrade(), new AddBookingHorizonUpgrade(), new AddWikiUpgrade(), new ResourceSetsUpgrade(), new AddWalletsUpgrade(), new AddProjectsUpgrade(), new WaitingListNoticesUpgrade(), new PaymentConfirmationUpgrade()];

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        WriteIndented = true,
    };

    private static readonly JsonSerializerOptions LineOptions = new(JsonSerializerDefaults.Web);

    public static string SectionEntry(BackupSection section) => $"sections/{JsonNamingPolicy.CamelCase.ConvertName(section.ToString())}.ndjson";

    /// <summary>Writes sections and manifest to <paramref name="output"/>.</summary>
    public static async Task WriteAsync(Stream output, Func<BackupSection, IAsyncEnumerable<BackupRecord>> records, IReadOnlyList<BackupSection> sections,
        Func<IReadOnlyList<BackupSectionInfo>, BackupManifest> manifest, CancellationToken ct)
    {
        await using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        var infos = new List<BackupSectionInfo>();
        foreach (var section in sections)
        {
            var entry = zip.CreateEntry(SectionEntry(section), CompressionLevel.Optimal);
            await using var stream = await entry.OpenAsync(ct);
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var count = 0;
            await foreach (var record in records(section).WithCancellation(ct))
            {
                var line = Encoding.UTF8.GetBytes(new JsonObject { ["table"] = record.Table, ["row"] = record.Row.DeepClone() }.ToJsonString(LineOptions) + "\n");
                sha.AppendData(line);
                await stream.WriteAsync(line, ct);
                count++;
            }

            infos.Add(new BackupSectionInfo(section, count, Convert.ToHexStringLower(sha.GetHashAndReset())));
        }

        var manifestEntry = zip.CreateEntry(ManifestEntry, CompressionLevel.Optimal);
        await using (var stream = await manifestEntry.OpenAsync(ct))
        {
            await JsonSerializer.SerializeAsync(stream, manifest(infos), JsonOptions, ct);
        }
    }

    /// <summary>Reads only the manifest.</summary>
    public static async Task<BackupManifest> ReadManifestAsync(Stream input, CancellationToken ct)
    {
        await using var zip = await OpenAsync(input, ct);
        return await ReadManifestAsync(zip, ct);
    }

    /// <summary>Checks the format version and every checksum and returns the manifest.</summary>
    public static async Task<BackupManifest> VerifyAsync(Stream input, CancellationToken ct)
    {
        await using var zip = await OpenAsync(input, ct);
        var manifest = await ReadManifestAsync(zip, ct);
        var upgrades = Upgrades;
        foreach (var section in manifest.Sections)
        {
            var entry = zip.GetEntry(SectionEntry(section.Name)) ?? throw Damaged();
            await using var stream = await entry.OpenAsync(ct);
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(buffer, ct)) > 0)
            {
                sha.AppendData(buffer, 0, read);
            }

            if (!string.Equals(Convert.ToHexStringLower(sha.GetHashAndReset()), section.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw Damaged();
            }
        }

        return manifest;
    }

    /// <summary>Records of the given sections, upgraded to <see cref="CurrentVersion"/>. Call <see cref="VerifyAsync"/> first.</summary>
    public static async IAsyncEnumerable<(BackupSection Section, BackupRecord Record)> ReadAsync(Stream input, IReadOnlyCollection<BackupSection> sections,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        await using var zip = await OpenAsync(input, ct);
        var manifest = await ReadManifestAsync(zip, ct);
        var upgrades = Upgrades;
        foreach (var section in manifest.Sections.Where(s => sections.Contains(s.Name)))
        {
            var entry = zip.GetEntry(SectionEntry(section.Name)) ?? throw Damaged();
            await using var stream = await entry.OpenAsync(ct);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            while (await reader.ReadLineAsync(ct) is { } line)
            {
                if (line.Length == 0)
                {
                    continue;
                }

                IEnumerable<BackupRecord> records;
                try
                {
                    var node = JsonNode.Parse(line)!.AsObject();
                    records = [new BackupRecord(node["table"]!.GetValue<string>(), node["row"]!.AsObject())];
                    for (var version = manifest.FormatVersion; version < CurrentVersion; version++)
                    {
                        var upgrade = upgrades.Single(u => u.FromVersion == version);
                        records = records.SelectMany(upgrade.Upgrade).ToList();
                    }
                }
                catch (Exception e) when (e is JsonException or InvalidOperationException or NullReferenceException or FormatException)
                {
                    throw Damaged();
                }

                foreach (var record in records)
                {
                    yield return (section.Name, record);
                }
            }
        }
    }

    private static async Task<ZipArchive> OpenAsync(Stream input, CancellationToken ct)
    {
        try
        {
            return await ZipArchive.CreateAsync(input, ZipArchiveMode.Read, leaveOpen: true, entryNameEncoding: null, ct);
        }
        catch (InvalidDataException)
        {
            throw Damaged();
        }
    }

    private static async Task<BackupManifest> ReadManifestAsync(ZipArchive zip, CancellationToken ct)
    {
        var entry = zip.GetEntry(ManifestEntry) ?? throw Damaged();
        BackupManifest? manifest;
        try
        {
            await using var stream = await entry.OpenAsync(ct);
            manifest = await JsonSerializer.DeserializeAsync<BackupManifest>(stream, JsonOptions, ct);
        }
        catch (Exception e) when (e is JsonException or InvalidDataException)
        {
            throw Damaged();
        }

        if (manifest is null || manifest.Sections is null)
        {
            throw Damaged();
        }

        if (manifest.FormatVersion > CurrentVersion)
        {
            throw new BackupFormatException(BackupProblem.NewerFormat,
                $"Backup format version {manifest.FormatVersion} is newer than the supported version {CurrentVersion}.");
        }

        return manifest;
    }

    private static BackupFormatException Damaged() => new(BackupProblem.Damaged, "The backup file is damaged.");
}

/// <summary>Version 2 adds the section <see cref="BackupSection.EmailTemplates"/>; records of version 1 are unchanged.</summary>
public sealed class AddEmailTemplatesUpgrade : IBackupUpgrade
{
    public int FromVersion => 1;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record) => [record];
}

/// <summary>Version 4 adds <c>AspNetUsers.TermsAcceptedAt</c> and <c>PrivacyPolicyConfirmedAt</c>; rows of version 3 restore them as null.</summary>
public sealed class AddLegalConfirmationsUpgrade : IBackupUpgrade
{
    public int FromVersion => 3;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record) => [record];
}

/// <summary>
/// Version 5 adds <c>ResourceOptionValues.Position</c>. Rows of version 4 get position 0, so their values keep the creation order
/// (see <see cref="Slotter.Bookables.ResourceOptionValue.Compare"/>).
/// </summary>
public sealed class AddOptionValuePositionUpgrade : IBackupUpgrade
{
    public int FromVersion => 4;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record)
    {
        if (record.Table != "ResourceOptionValues")
        {
            return [record];
        }

        var row = record.Row.DeepClone().AsObject();
        row["Position"] = 0;
        return [record with { Row = row }];
    }
}

/// <summary>Version 6 adds the event template tables to <see cref="BackupSection.Events"/>; records of version 5 are unchanged.</summary>
public sealed class AddEventTemplatesUpgrade : IBackupUpgrade
{
    public int FromVersion => 5;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record) => [record];
}

/// <summary>Version 7 adds <c>AspNetUsers.CalendarFeedToken</c>; rows of version 6 restore without a subscription link.</summary>
public sealed class AddCalendarFeedTokenUpgrade : IBackupUpgrade
{
    public int FromVersion => 6;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record) => [record];
}

/// <summary>Version 8 adds <c>AspNetUsers.PreferredCulture</c>; rows of version 7 restore without one, set at the next sign-in.</summary>
public sealed class AddPreferredCultureUpgrade : IBackupUpgrade
{
    public int FromVersion => 7;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record) => [record];
}

/// <summary>Version 9 adds translations to translatable content and to the names stored with bookings; rows of version 8 get none.</summary>
public sealed class AddContentTranslationsUpgrade : IBackupUpgrade
{
    public static readonly IReadOnlySet<string> Tables = new HashSet<string>
    {
        "Resources", "ResourceGroups", "ResourceOptions", "ResourceOptionValues", "Announcements", "Events", "EventTemplates",
    };

    public int FromVersion => 8;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record)
    {
        switch (record.Table)
        {
            case "Bookings":
                return Snapshot(record, "ResourceNameTranslations");
            case "BookingValues":
                return Snapshot(record, "OptionNameTranslations", "ValueNameTranslations");
        }

        if (!Tables.Contains(record.Table))
        {
            return [record];
        }

        var row = record.Row.DeepClone().AsObject();
        row["Translations"] = new JsonObject();
        return [record with { Row = row }];
    }

    private static IEnumerable<BackupRecord> Snapshot(BackupRecord record, params string[] columns)
    {
        var row = record.Row.DeepClone().AsObject();
        foreach (var column in columns)
        {
            row[column] = new JsonObject();
        }

        return [record with { Row = row }];
    }
}

/// <summary>
/// Version 10 defines booking fields once and assigns them with <c>BookingFieldAssignments</c>. Each field row of version 9 becomes a field
/// without owner, position and "required", and an assignment to its former resource or group with the field's id. Identical fields are not
/// merged as the database migration does: each keeps its own id, so answers in the same backup stay linked.
/// </summary>
public sealed class SharedBookingFieldsUpgrade : IBackupUpgrade
{
    private static readonly string[] AssignmentColumns = ["ResourceId", "ResourceGroupId", "Position", "Required"];

    public int FromVersion => 9;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record)
    {
        if (record.Table != "BookingFields")
        {
            return [record];
        }

        var field = record.Row.DeepClone().AsObject();
        var assignment = new JsonObject { ["Id"] = field["Id"]?.DeepClone(), ["FieldId"] = field["Id"]?.DeepClone() };
        foreach (var column in AssignmentColumns)
        {
            assignment[column] = field[column]?.DeepClone();
            field.Remove(column);
        }

        return [record with { Row = field }, new BackupRecord("BookingFieldAssignments", assignment)];
    }
}

/// <summary>Version 11 removes <c>EventTemplates.ResponsibleUserId</c>; templates of version 10 lose their responsible user.</summary>
public sealed class RemoveEventTemplateResponsibleUpgrade : IBackupUpgrade
{
    public int FromVersion => 10;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record)
    {
        if (record.Table != "EventTemplates")
        {
            return [record];
        }

        var row = record.Row.DeepClone().AsObject();
        row.Remove("ResponsibleUserId");
        return [record with { Row = row }];
    }
}

/// <summary>
/// Version 12 moves booking settings to resource groups. Resources of version 11 are marked with
/// <see cref="Slotter.Bookables.ResourceOverrides.Unmigrated"/>; <see cref="Slotter.Bookables.ResourceSettingsUpgrade"/> turns their values into
/// group defaults and overrides after the restore. Groups keep no settings columns: a restored group that matches an existing one keeps
/// its settings, a new one gets the database defaults and no default schedule, which marks it for the upgrade. Access rows lose their kind.
/// </summary>
public sealed class AddResourceGroupDefaultsUpgrade : IBackupUpgrade
{
    public int FromVersion => 11;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record)
    {
        var row = record.Row.DeepClone().AsObject();
        switch (record.Table)
        {
            case "Resources":
                row["Overrides"] = (int)Slotter.Bookables.ResourceOverrides.Unmigrated;
                break;
            case "ResourceRoles":
                row.Remove("Kind");
                break;
            default:
                return [record];
        }

        return [record with { Row = row }];
    }
}

/// <summary>
/// Version 13 adds the optional display name of options (none) and the unique name of booking fields. Fields are named like the database
/// migration names them: rows come in id order, and a name already given in this backup gets " (2)", " (3)" …, so a backup taken before the
/// update matches the migrated fields. One instance serves one read.
/// </summary>
public sealed class InternalNamesUpgrade : IBackupUpgrade
{
    private readonly HashSet<string> _names = [];

    public int FromVersion => 12;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record)
    {
        switch (record.Table)
        {
            case "ResourceOptions":
            {
                var row = record.Row.DeepClone().AsObject();
                row["DisplayName"] = null;
                return [record with { Row = row }];
            }
            case "BookingFields":
            {
                var row = record.Row.DeepClone().AsObject();
                var name = Bookings.BookingFieldNames.Unique(row["Label"]?.GetValue<string>() ?? "", _names);
                _names.Add(Bookables.Resource.Normalize(name));
                row["Name"] = name;
                row["NormalizedName"] = Bookables.Resource.Normalize(name);
                return [record with { Row = row }];
            }
            default:
                return [record];
        }
    }
}

/// <summary>Version 13 → 14: budgets; bookings, registrations and payments got nullable budget columns that restore as null.</summary>
public sealed class AddBudgetsUpgrade : IBackupUpgrade
{
    public int FromVersion => 13;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record) => [record];
}

/// <summary>
/// Version 14 → 15: minimum number of participants; events and event templates got nullable minimum columns and events the flag of an
/// automatic cancellation, which restore as null and false.
/// </summary>
public sealed class AddEventMinimumParticipantsUpgrade : IBackupUpgrade
{
    public int FromVersion => 14;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record) => [record];
}

/// <summary>Version 15 → 16: resource groups and resources got a nullable booking horizon that restores as null (no limit).</summary>
public sealed class AddBookingHorizonUpgrade : IBackupUpgrade
{
    public int FromVersion => 15;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record) => [record];
}

/// <summary>
/// Version 17 → 18: resources have a kind and a set. Every resource becomes a single resource with one instance, like the database
/// migration does. Blocked instances move from each block to its resources; the catalog reads blocks before their resources, so the
/// step keeps the values of the blocks read so far.
/// </summary>
public sealed class ResourceSetsUpgrade : IBackupUpgrade
{
    private readonly Dictionary<int, int?> _blockedInstances = [];

    public int FromVersion => 17;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record)
    {
        var row = record.Row.DeepClone().AsObject();
        switch (record.Table)
        {
            case "Resources":
                row["Instances"] = 1;
                row["Kind"] = (int)Bookables.ResourceKind.Single;
                row["SetId"] = null;
                break;
            case "BlockedTimes":
                _blockedInstances[row["Id"]!.GetValue<int>()] = row["Instances"]?.GetValue<int?>();
                row.Remove("Instances");
                break;
            case "BlockedTimeResources":
                row["Instances"] = _blockedInstances.GetValueOrDefault(row["BlockedTimeId"]!.GetValue<int>());
                break;
            default:
                return [record];
        }

        return [record with { Row = row }];
    }
}

/// <summary>Version 16 → 17 adds the section <see cref="BackupSection.Wiki"/>; records of version 16 are unchanged.</summary>
public sealed class AddWikiUpgrade : IBackupUpgrade
{
    public int FromVersion => 16;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record) => [record];
}

/// <summary>
/// Version 18 → 19: wallets (new section) and payments with a manual amount and payment details, which restore as null: a "paid" entry
/// then covers the whole amount, as before.
/// </summary>
public sealed class AddWalletsUpgrade : IBackupUpgrade
{
    public int FromVersion => 18;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record) => [record];
}

/// <summary>Version 19 → 20 adds the section <see cref="BackupSection.Projects"/>; records of version 19 are unchanged.</summary>
public sealed class AddProjectsUpgrade : IBackupUpgrade
{
    public int FromVersion => 19;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record) => [record];
}

/// <summary>
/// Version 20 → 21: events got the nullable count of free places announced to the waiting list, which restores as null. Waiting-list
/// entries lose answers and budget like in the migration; their fee stays, and the waiting-list job refunds a wallet payment after the
/// restore and clears it.
/// </summary>
public sealed class WaitingListNoticesUpgrade : IBackupUpgrade
{
    public int FromVersion => 20;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record)
    {
        if (record.Table != "EventRegistrations" || record.Row["Status"]?.ToString() != nameof(Events.EventRegistrationStatus.Waiting))
        {
            return [record];
        }

        var row = record.Row.DeepClone().AsObject();
        row["Answers"] = row["Answers"] is JsonArray ? new JsonArray() : "[]";
        row["BudgetId"] = null;
        row["BudgetPurpose"] = null;
        return [record with { Row = row }];
    }
}

/// <summary>
/// Version 21 → 22: bookings and registrations got a confirmation time and a payment deadline. Older bookings and registrations were valid
/// when saved, so they restore as confirmed then, without deadline.
/// </summary>
public sealed class PaymentConfirmationUpgrade : IBackupUpgrade
{
    public int FromVersion => 21;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record)
    {
        if (record.Table is not ("Bookings" or "EventRegistrations"))
        {
            return [record];
        }

        var row = record.Row.DeepClone().AsObject();
        row["ConfirmedAt"] = record.Table == "Bookings" ? row["CreatedAt"]?.DeepClone()
            : row["Status"]?.ToString() is nameof(Events.EventRegistrationStatus.Registered) or nameof(Events.EventRegistrationStatus.Cancelled)
                ? row["RegisteredAt"]?.DeepClone()
                : null;
        row["PaymentDueAt"] = null;
        return [record with { Row = row }];
    }
}
