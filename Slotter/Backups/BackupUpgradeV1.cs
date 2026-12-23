using System.Text.Json.Nodes;

namespace Slotter.Backups;

/// <summary>Format 1 → 2: the single completion role of an event (<c>Events.CompletionRoleId</c>) moves to <c>EventCompletionRoles</c>.</summary>
public sealed class BackupUpgradeV1 : IBackupUpgrade
{
    public int FromVersion => 1;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record)
    {
        if (record.Table != "Events")
        {
            yield return record;
            yield break;
        }

        var row = record.Row.DeepClone().AsObject();
        var roleId = row["CompletionRoleId"]?.GetValue<string>();
        row.Remove("CompletionRoleId");
        yield return record with { Row = row };
        if (roleId is not null)
        {
            yield return new BackupRecord("EventCompletionRoles", new JsonObject { ["EventId"] = row["Id"]?.DeepClone(), ["RoleId"] = roleId });
        }
    }
}
