using System.Text.Json.Nodes;
using Slotter.Authorization;

namespace Slotter.Backups;

/// <summary>
/// Format 1 → 2: the single completion role of an event (<c>Events.CompletionRoleId</c>) moves to <c>EventCompletionRoles</c>, and roles with
/// <see cref="Permissions.ManageRoles"/> also get <see cref="Permissions.ManageRoleMembers"/>, which format 1 did not know.
/// </summary>
public sealed class BackupUpgradeV1 : IBackupUpgrade
{
    public int FromVersion => 1;

    public IEnumerable<BackupRecord> Upgrade(BackupRecord record)
    {
        if (record.Table == "AspNetRoleClaims")
        {
            yield return record;
            if (record.Row["ClaimType"]?.GetValue<string>() == Permissions.ClaimType && record.Row["ClaimValue"]?.GetValue<string>() == Permissions.ManageRoles)
            {
                // Negated id: claim ids are positive, so the added claim cannot collide with another claim of the backup.
                var claim = record.Row.DeepClone().AsObject();
                claim["Id"] = -record.Row["Id"]!.GetValue<int>();
                claim["ClaimValue"] = Permissions.ManageRoleMembers;
                yield return record with { Row = claim };
            }

            yield break;
        }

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
