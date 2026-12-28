using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Backups;
using Slotter.BlockedTimes;
using Slotter.Data;
using Slotter.Budgets;
using Slotter.Bookables;
using Slotter.EventLog;
using Slotter.Tests.Bookings;

namespace Slotter.Tests.Backups;

public sealed class BackupServiceTests : BookingTestBase
{
    private readonly BackupService _backups;

    public BackupServiceTests() => _backups = Scope.ServiceProvider.GetRequiredService<BackupService>();

    private static readonly IReadOnlyList<BackupSection> All = Enum.GetValues<BackupSection>();

    private async Task<ApplicationDbContext> DbAsync() =>
        await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();

    private async Task<BackupInfo> CreateAsync(params BackupSection[] sections)
    {
        var result = await _backups.CreateAsync(Admin, sections.Length == 0 ? BackupCatalog.DefaultSections : sections, withoutSecrets: false);
        Assert.True(result.Succeeded, result.Message ?? result.Problem.ToString());
        return result.Value!;
    }

    private static RestoreRequest Request(IReadOnlyList<BackupSection> sections, bool preferBackup = false, bool delete = false) =>
        new(sections, All.ToDictionary(s => s, _ => new SectionStrategy(preferBackup, delete)));

    private async Task<RestoreOutcome> RestoreAsync(BackupInfo backup, RestoreRequest request)
    {
        var result = await _backups.RestoreAsync(Admin, backup.FileName, request);
        Assert.True(result.Succeeded, result.Message ?? result.Problem.ToString());
        return result.Value!;
    }

    private async Task<RestoreSectionPreview> PreviewAsync(BackupInfo backup, BackupSection section)
    {
        var result = await _backups.PreviewAsync(Admin, backup.FileName, [section]);
        Assert.True(result.Succeeded, result.Message ?? result.Problem.ToString());
        return result.Value!.Previews.Single(p => p.Section == section);
    }

    /// <summary>Gives the database another instance ID, so the backups taken so far count as from another instance.</summary>
    private async Task BecomeOtherInstanceAsync()
    {
        await using var db = await DbAsync();
        await db.Database.ExecuteSqlRawAsync("UPDATE \"InstanceSettings\" SET \"InstanceId\" = {0}", [Guid.NewGuid()]);
    }

    /// <summary>Changes rows of <paramref name="table"/> in the backup file and updates the section checksums, so the file stays valid.</summary>
    private Task RewriteRowsAsync(BackupInfo backup, string table, Action<JsonObject> change) =>
        RewriteAsync(backup, node =>
        {
            if (node["table"]!.GetValue<string>() == table)
            {
                change(node["row"]!.AsObject());
            }

            return true;
        });

    /// <summary>
    /// Changes or drops records of the backup file (<paramref name="keep"/> returns false to drop one), changes the manifest and updates the
    /// section checksums, so the file stays valid.
    /// </summary>
    private async Task RewriteAsync(BackupInfo backup, Func<JsonObject, bool> keep, Func<string, string>? changeManifest = null)
    {
        var path = Path.Combine(_backups.Directory, backup.FileName);
        var entries = new Dictionary<string, string>();
        await using (var source = await ZipArchive.CreateAsync(File.OpenRead(path), ZipArchiveMode.Read, false, null))
        {
            foreach (var entry in source.Entries)
            {
                using var reader = new StreamReader(await entry.OpenAsync());
                entries[entry.FullName] = await reader.ReadToEndAsync();
            }
        }

        static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
        var manifest = entries[BackupFormat.ManifestEntry];
        foreach (var name in entries.Keys.Where(n => n != BackupFormat.ManifestEntry).ToList())
        {
            var lines = new List<string>();
            foreach (var line in entries[name].Split('\n'))
            {
                if (line.Length == 0 || JsonNode.Parse(line) is not JsonObject node)
                {
                    lines.Add(line);
                }
                else if (keep(node))
                {
                    lines.Add(node.ToJsonString());
                }
            }

            var text = string.Join('\n', lines);
            manifest = manifest.Replace(Hash(entries[name]), Hash(text));
            entries[name] = text;
        }

        entries[BackupFormat.ManifestEntry] = changeManifest is null ? manifest : changeManifest(manifest);
        await using (var target = await ZipArchive.CreateAsync(File.Create(path), ZipArchiveMode.Create, false, null))
        {
            foreach (var (name, text) in entries)
            {
                await using var writer = new StreamWriter(await target.CreateEntry(name).OpenAsync(), new UTF8Encoding(false));
                await writer.WriteAsync(text);
            }
        }
    }

    [Fact]
    public async Task Format_1_backup_restores_the_completion_role_of_an_event_and_role_members_permission()
    {
        await InitAsync();
        await using (var db = await DbAsync())
        {
            db.Roles.Add(new IdentityRole("Laser") { Id = "laser", NormalizedName = "LASER" });
            db.Roles.Add(new IdentityRole("Role managers") { Id = "managers", NormalizedName = "ROLE MANAGERS" });
            db.RoleClaims.Add(new IdentityRoleClaim<string> { RoleId = "managers", ClaimType = Slotter.Authorization.Permissions.ClaimType, ClaimValue = "ManageRoles" });
            var ev = new Slotter.Events.Event { Name = "Introduction", Start = At(Monday, "13:00"), End = At(Monday, "15:00"), CreatedAt = Monday, ChangedAt = Monday };
            ev.CompletionRoles.Add(new Slotter.Events.EventCompletionRole { RoleId = "laser" });
            db.Events.Add(ev);
            await db.SaveChangesAsync();
        }

        var backup = await CreateAsync(BackupSection.Roles, BackupSection.Events);
        // Turn the file into format 1: the role is a column of the event, and there is no EventCompletionRoles table.
        await RewriteAsync(backup, node =>
        {
            var table = node["table"]!.GetValue<string>();
            if (table == "Events")
            {
                node["row"]!["CompletionRoleId"] = "laser";
            }

            return table != "EventCompletionRoles";
        }, manifest =>
        {
            var node = JsonNode.Parse(manifest)!;
            node["formatVersion"] = 1;
            return node.ToJsonString();
        });
        await using (var db = await DbAsync())
        {
            await db.Events.ExecuteDeleteAsync();
            await db.Roles.Where(r => r.Id == "managers").ExecuteDeleteAsync();
        }

        await RestoreAsync(backup, Request([BackupSection.Roles, BackupSection.Events]));

        await using (var db = await DbAsync())
        {
            var ev = await db.Events.Include(e => e.CompletionRoles).SingleAsync();
            Assert.Equal("Introduction", ev.Name);
            Assert.Equal(["laser"], ev.CompletionRoles.Select(r => r.RoleId));
            Assert.Equal(["ManageRoleMembers", "ManageRoles"],
                await db.RoleClaims.Where(c => c.RoleId == "managers").Select(c => c.ClaimValue).OrderBy(v => v).ToListAsync());
        }
    }

    /// <summary>
    /// A format 9 backup taken before the update had a field per group. After the update merged them, a restore brings the merged-away
    /// field back as an unassigned field; the groups keep the merged field unless the backup is preferred.
    /// </summary>
    [Fact]
    public async Task Format_9_backup_restores_merged_fields_as_separate_fields()
    {
        await InitAsync();
        var groups = Scope.ServiceProvider.GetRequiredService<ResourceGroupService>();
        Slotter.Bookings.BookingField PaidBy(string name) => new() { Name = name, Label = "Paid by", Type = Slotter.Bookings.BookingAttributeType.Select, Choices = ["Team", "Invoice"] };
        var printers = (await groups.SaveAsync(Admin, new ResourceGroup { Name = "3D printing", DefaultScheduleId = Lab, FieldAssignments = TestFields.Assign(PaidBy("Paid by")) })).Id!.Value;
        var wood = (await groups.SaveAsync(Admin, new ResourceGroup { Name = "Wood shop", DefaultScheduleId = Lab, FieldAssignments = TestFields.Assign(PaidBy("Paid by (wood)")) })).Id!.Value;
        var backup = await CreateAsync(BackupSection.Resources);
        // Format 9: owner, position and "required" are columns of the field; there is no assignment table.
        var assignments = new Dictionary<int, JsonObject>();
        await RewriteAsync(backup, node =>
        {
            if (node["table"]!.GetValue<string>() == "BookingFieldAssignments")
            {
                assignments[node["row"]!["FieldId"]!.GetValue<int>()] = node["row"]!.AsObject();
                return false;
            }

            return true;
        });
        await RewriteAsync(backup, node =>
        {
            if (node["table"]!.GetValue<string>() == "BookingFields")
            {
                var row = node["row"]!.AsObject();
                var assignment = assignments[row["Id"]!.GetValue<int>()];
                foreach (var column in new[] { "ResourceId", "ResourceGroupId", "Position", "Required" })
                {
                    row[column] = assignment[column]?.DeepClone();
                }
            }

            return true;
        }, manifest =>
        {
            var node = JsonNode.Parse(manifest)!;
            node["formatVersion"] = 9;
            return node.ToJsonString();
        });
        // The update merges the two identical fields into the first.
        int kept, merged;
        await using (var db = await DbAsync())
        {
            (kept, merged) = (await db.BookingFields.MinAsync(f => f.Id), await db.BookingFields.MaxAsync(f => f.Id));
            await db.BookingFieldAssignments.Where(a => a.FieldId == merged).ExecuteUpdateAsync(s => s.SetProperty(a => a.FieldId, kept));
            await db.BookingFields.Where(f => f.Id == merged).ExecuteDeleteAsync();
        }

        await RestoreAsync(backup, Request([BackupSection.Resources]));
        await using (var db = await DbAsync())
        {
            Assert.Equal(2, await db.BookingFields.CountAsync());
            Assert.Equal([kept, kept], await db.BookingFieldAssignments.OrderBy(a => a.ResourceGroupId).Select(a => a.FieldId).ToListAsync());
        }

        await RestoreAsync(backup, Request([BackupSection.Resources], preferBackup: true));
        await using (var db = await DbAsync())
        {
            var fieldOfWood = await db.BookingFieldAssignments.Where(a => a.ResourceGroupId == wood).Select(a => a.FieldId).SingleAsync();
            Assert.NotEqual(kept, fieldOfWood);
            Assert.Equal(kept, await db.BookingFieldAssignments.Where(a => a.ResourceGroupId == printers).Select(a => a.FieldId).SingleAsync());
        }
    }

    /// <summary>
    /// A format 12 backup taken before the update has fields without names and options without display names. The upgrade names the fields
    /// as the migration did, so the backup matches the migrated data, in this instance and in another one.
    /// </summary>
    [Fact]
    public async Task Format_12_backup_matches_the_migrated_field_names()
    {
        await InitAsync();
        var groups = Scope.ServiceProvider.GetRequiredService<ResourceGroupService>();
        Slotter.Bookings.BookingField Purpose(string name, int maxLength) =>
            new() { Name = name, Label = "Purpose", Type = Slotter.Bookings.BookingAttributeType.Text, MaxLength = maxLength };
        await groups.SaveAsync(Admin, new ResourceGroup { Name = "3D printing", DefaultScheduleId = Lab, FieldAssignments = TestFields.Assign(Purpose("Purpose", 100)) });
        await groups.SaveAsync(Admin, new ResourceGroup { Name = "Wood shop", DefaultScheduleId = Lab, FieldAssignments = TestFields.Assign(Purpose("Purpose (2)", 200)) });
        await Scope.ServiceProvider.GetRequiredService<ResourceOptionService>()
            .SaveAsync(Admin, new ResourceOption { Name = "Material", Values = [new ResourceOptionValue { Name = "PLA" }] });
        var backup = await CreateAsync(BackupSection.Resources);
        await RewriteAsync(backup, node =>
        {
            var row = node["row"]!.AsObject();
            switch (node["table"]!.GetValue<string>())
            {
                case "BookingFields":
                    row.Remove("Name");
                    row.Remove("NormalizedName");
                    break;
                case "ResourceOptions":
                    row.Remove("DisplayName");
                    break;
            }

            return true;
        }, manifest =>
        {
            var node = JsonNode.Parse(manifest)!;
            node["formatVersion"] = 12;
            return node.ToJsonString();
        });

        var preview = await PreviewAsync(backup, BackupSection.Resources);
        Assert.Equal((0, 0), (preview.New, preview.Conflicting));

        await BecomeOtherInstanceAsync();
        preview = await PreviewAsync(backup, BackupSection.Resources);
        Assert.Equal((0, 0), (preview.New, preview.Conflicting));
    }

    private async Task<int> BlockAsync(int resource, DateTime start, string reason)
    {
        var result = await Scope.ServiceProvider.GetRequiredService<BlockedTimeService>()
            .SaveAsync(Admin, null, null, new BlockedTimeInput([resource], start, start.AddHours(1), null, reason));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    [Fact]
    public async Task Deleted_resource_comes_back_with_its_bookings()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("Printer");
        for (var i = 0; i < 4; i++)
        {
            await BookAsync(Jdoe, At(Monday, "13:00").AddDays(i), At(Monday, "14:00").AddDays(i), laser);
        }

        var backup = await CreateAsync();
        Assert.True((await Resources.DeleteAsync(Admin, laser)).Succeeded);

        var preview = await PreviewAsync(backup, BackupSection.Resources);
        Assert.Equal((1, 0), (preview.New, preview.Conflicting));
        Assert.Equal(4, (await PreviewAsync(backup, BackupSection.Bookings)).New);

        await RestoreAsync(backup, Request([BackupSection.Resources, BackupSection.Bookings]));

        await using var db = await DbAsync();
        var restored = await db.Resources.SingleAsync(r => r.Name == "Laser cutter");
        Assert.Equal(laser, restored.Id);
        Assert.Equal(4, await db.Bookings.CountAsync(b => b.ResourceId == laser && b.UserId == Jdoe.Id));
        Assert.True(await db.Resources.AnyAsync(r => r.Id == printer));
        Assert.Equal(2, (await _backups.ListCoreAsync(default)).Count);
        Assert.Contains((await _backups.ListCoreAsync(default)), b => b.Kind == BackupKind.BeforeRestore);
    }

    [Fact]
    public async Task Conflicting_record_takes_backup_values_only_when_preferred()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.Description = "Old");
        var backup = await CreateAsync(BackupSection.Resources);
        await using (var db = await DbAsync())
        {
            await db.Resources.Where(r => r.Id == laser).ExecuteUpdateAsync(s => s.SetProperty(r => r.Description, "New"));
        }

        var preview = await PreviewAsync(backup, BackupSection.Resources);
        var conflict = Assert.Single(preview.Conflicts);
        Assert.Equal("Laser cutter", conflict.Label);
        Assert.Contains(conflict.Changes, c => c is { Field: "Description", Backup: "Old", System: "New" });

        await RestoreAsync(backup, Request([BackupSection.Resources]));
        await using (var db = await DbAsync())
        {
            Assert.Equal("New", (await db.Resources.SingleAsync(r => r.Id == laser)).Description);
        }

        await RestoreAsync(backup, Request([BackupSection.Resources], preferBackup: true));
        await using (var db = await DbAsync())
        {
            Assert.Equal("Old", (await db.Resources.SingleAsync(r => r.Id == laser)).Description);
        }
    }

    [Fact]
    public async Task Merge_restore_of_a_version_9_backup_keeps_the_settings_of_an_existing_group()
    {
        await InitAsync();
        var groups = Scope.ServiceProvider.GetRequiredService<ResourceGroupService>();
        var saved = await groups.SaveAsync(Admin, new ResourceGroup { Name = "Lasers", DefaultScheduleId = Lab, Defaults = { Price = 5m, BookableByAll = true } });
        var group = saved.Id!.Value;
        var cutter = (await Resources.SaveAsync(Admin, new Resource { Name = "Laser cutter", GroupId = group })).Id!.Value;
        var engraver = (await Resources.SaveAsync(Admin, new Resource { Name = "Engraver", GroupId = group, Price = 9m })).Id!.Value;
        var backup = await CreateAsync(BackupSection.Resources);
        // Format 9: groups without settings (a changed description makes the group conflict), resources with all values of their own.
        await RewriteAsync(backup, node =>
        {
            var row = node["row"]!.AsObject();
            switch (node["table"]!.GetValue<string>())
            {
                case "ResourceGroups":
                    foreach (var column in new[] { "Price", "PriceUnit", "SlotMinutes", "MinDurationMinutes", "EndRule", "CancellationDeadlineMinutes",
                                 "BufferBeforeMinutes", "BufferAfterMinutes", "BookableByAll", "DefaultScheduleId" })
                    {
                        row.Remove(column);
                    }

                    row["Description"] = "From the backup";
                    break;
                case "Resources":
                    row.Remove("Overrides");
                    row["Price"] = row["Name"]!.GetValue<string>() == "Engraver" ? 9m : 5m;
                    row["DefaultScheduleId"] = Lab;
                    row["BookableByAll"] = true;
                    row["CancellationDeadlineMinutes"] = 1440;
                    break;
                case "ResourceRoles":
                    row["Kind"] = "Access";
                    break;
            }

            return node["table"]!.GetValue<string>() is not ("ResourceGroupRoles" or "ResourceGroupRoleSchedules");
        }, manifest =>
        {
            var node = JsonNode.Parse(manifest)!;
            node["formatVersion"] = 9;
            return node.ToJsonString();
        });
        await using (var db = await DbAsync())
        {
            await db.Resources.Where(r => r.Id == engraver).ExecuteUpdateAsync(s => s.SetProperty(r => r.Instances, 2));
        }

        await RestoreAsync(backup, Request([BackupSection.Resources], preferBackup: true));

        var restored = (await groups.GetAsync(group))!;
        Assert.Equal(("From the backup", 5m, (int?)Lab, true), (restored.Description, restored.Defaults.Price, restored.DefaultScheduleId, restored.Defaults.BookableByAll));
        var inheriting = (await Resources.GetAsync(cutter))!;
        Assert.Equal((5m, ResourceOverrides.None), (inheriting.Price, inheriting.Overrides));
        var overriding = (await Resources.GetAsync(engraver))!;
        Assert.Equal((9m, 1, ResourceOverrides.Price), (overriding.Price, overriding.Instances, overriding.Overrides));
    }

    [Fact]
    public async Task Restore_into_another_instance_twice_adds_bookings_once_and_matches_users_by_email()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        for (var i = 0; i < 5; i++)
        {
            await BookAsync(Jdoe, At(Monday, "13:00").AddDays(i), At(Monday, "14:00").AddDays(i), laser);
        }

        var backup = await CreateAsync(BackupSection.Bookings);
        await BecomeOtherInstanceAsync();
        await using (var db = await DbAsync())
        {
            await db.Bookings.ExecuteDeleteAsync();
        }

        await RestoreAsync(backup, Request([BackupSection.Bookings]));
        await RestoreAsync(backup, Request([BackupSection.Bookings]));

        await using (var db = await DbAsync())
        {
            Assert.Equal(5, await db.Bookings.CountAsync(b => b.UserId == Jdoe.Id && b.ResourceId == laser));
            Assert.Equal(1, await db.Users.CountAsync(u => u.NormalizedEmail == "JDOE@EXAMPLE.ORG"));
            Assert.Equal(1, await db.Resources.CountAsync(r => r.Name == "Laser cutter"));
        }
    }

    [Fact]
    public async Task Merge_restore_recounts_sets_and_gives_members_the_group_of_their_set()
    {
        await InitAsync();
        var prusa = await CreateResourceAsync("Prusa MK4", r => r.Instances = 2);
        var backup = await CreateAsync(BackupSection.Resources);
        var otherGroup = (await Scope.ServiceProvider.GetRequiredService<ResourceGroupService>()
            .SaveAsync(Admin, new ResourceGroup { DefaultScheduleId = Lab, Name = "Other printers" })).Id!.Value;
        await using (var db = await DbAsync())
        {
            // Bypasses the service, as a merge would: one member gone without a recount, the set in another group.
            await db.Resources.Where(r => r.Name == "Prusa MK4 2").ExecuteDeleteAsync();
            await db.Resources.Where(r => r.Id == prusa).ExecuteUpdateAsync(u => u.SetProperty(r => r.GroupId, otherGroup));
        }

        await RestoreAsync(backup, Request([BackupSection.Resources]));

        await using (var db = await DbAsync())
        {
            Assert.Equal(2, await db.Resources.Where(r => r.Id == prusa).Select(r => r.Instances).SingleAsync());
            Assert.All(await db.Resources.Where(r => r.SetId == prusa).ToListAsync(), m => Assert.Equal(otherGroup, m.GroupId));
            Assert.Equal(2, await db.Resources.CountAsync(r => r.SetId == prusa));
        }
    }

    [Fact]
    public async Task Email_templates_of_another_instance_are_restored_by_type_and_language()
    {
        await InitAsync();
        var templates = Scope.ServiceProvider.GetRequiredService<Slotter.Email.EmailTemplateService>();
        Assert.Empty(await templates.SaveAsync(Admin, Slotter.Email.EmailTypes.Invitation, "de",
            new Slotter.Email.EmailTemplateInput("Willkommen", "<p>Hallo {RecipientName}</p>", "Passwort setzen")));
        var backup = await CreateAsync(BackupSection.EmailTemplates);
        await BecomeOtherInstanceAsync();
        Assert.Empty(await templates.SaveAsync(Admin, Slotter.Email.EmailTypes.Invitation, "de",
            new Slotter.Email.EmailTemplateInput("Anders", "<p>Anders</p>", "Anders")));

        await RestoreAsync(backup, Request([BackupSection.EmailTemplates], preferBackup: true));
        await RestoreAsync(backup, Request([BackupSection.EmailTemplates], preferBackup: true));

        var restored = await templates.GetAsync(Slotter.Email.EmailTypes.Invitation, "de");
        Assert.Equal(("Willkommen", "<p>Hallo {RecipientName}</p>", "Passwort setzen", true),
            (restored.Subject, restored.BodyHtml, restored.ActionLabel, restored.Customized));
        await using var db = await DbAsync();
        Assert.Equal(1, await db.EmailTemplates.CountAsync());
    }

    [Fact]
    public async Task Delete_mode_replaces_a_section()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        await BlockAsync(laser, At(Monday, "12:00"), "Maintenance");
        var backup = await CreateAsync(BackupSection.BlockedTimes);
        var extra = await BlockAsync(laser, At(Monday, "15:00"), "Cleaning");

        Assert.Equal(1, (await PreviewAsync(backup, BackupSection.BlockedTimes)).OnlyInSystem);
        await RestoreAsync(backup, Request([BackupSection.BlockedTimes], delete: true));

        await using var db = await DbAsync();
        Assert.False(await db.BlockedTimes.AnyAsync(b => b.Id == extra));
        Assert.Equal(1, await db.BlockedTimes.CountAsync());
    }

    [Fact]
    public async Task Budgets_with_members_and_charges_are_restored()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var budgets = Scope.ServiceProvider.GetRequiredService<BudgetService>();
        var input = new BudgetInput("Drone prototype", null, Anna.Id, [Jdoe.Id], 500m, DateOnly.FromDateTime(Monday), DateOnly.FromDateTime(Monday.AddMonths(6)), false);
        var id = (await budgets.CreateAsync(Admin, input)).Id!.Value;
        var booking = await BookAsync(Jdoe, new Slotter.Bookings.BookingRequest(Jdoe.Id, At(Monday, "13:00"), At(Monday, "14:00"), laser, [], BudgetId: id, BudgetPurpose: "Print"));
        var backup = await CreateAsync(BackupSection.Budgets, BackupSection.Bookings);
        var extra = (await budgets.CreateAsync(Admin, input with { Name = "Solar boat" })).Id!.Value;
        Assert.True((await budgets.ChangeAsync(Admin, id, input with { MemberIds = [] })).Succeeded);

        Assert.Equal(1, (await PreviewAsync(backup, BackupSection.Budgets)).OnlyInSystem);
        await RestoreAsync(backup, Request([BackupSection.Budgets], preferBackup: true, delete: true));

        await using var db = await DbAsync();
        Assert.False(await db.Budgets.AnyAsync(p => p.Id == extra));
        var restored = await db.Budgets.Include(p => p.Members).SingleAsync(p => p.Id == id);
        Assert.Equal([Jdoe.Id], restored.Members.Select(m => m.UserId));
        Assert.Equal(id, (await db.Bookings.SingleAsync(b => b.Id == booking)).BudgetId);
    }

    [Fact]
    public async Task Restore_of_an_older_backup_keeps_the_built_in_roles()
    {
        // Backup from before "Signed-in users" was built in: a custom role with that name, with a permission and a member.
        await InitAsync();
        const string signedIn = Slotter.Authorization.BuiltInRoles.SignedInUsersId;
        await using (var db = await DbAsync())
        {
            db.Roles.Add(new IdentityRole { Id = "staff-role", Name = "Workshop crew", NormalizedName = "WORKSHOP CREW" });
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = Jdoe.Id, RoleId = "staff-role" });
            db.RoleClaims.Add(new IdentityRoleClaim<string> { RoleId = signedIn, ClaimType = Slotter.Authorization.Permissions.ClaimType,
                ClaimValue = Slotter.Authorization.Permissions.ManageRoles });
            await db.SaveChangesAsync();
        }

        var backup = await CreateAsync(BackupSection.Roles, BackupSection.Users);
        await RewriteRowsAsync(backup, "AspNetRoles", row =>
        {
            if (row["Id"]!.GetValue<string>() == signedIn)
            {
                row["Id"] = "legacy-role";
            }
        });
        await RewriteRowsAsync(backup, "AspNetRoleClaims", row =>
        {
            if (row["RoleId"]!.GetValue<string>() == signedIn)
            {
                row["RoleId"] = "legacy-role";
            }
        });
        await RewriteRowsAsync(backup, "AspNetUserRoles", row =>
        {
            if (row["RoleId"]!.GetValue<string>() == "staff-role")
            {
                row["RoleId"] = signedIn;
            }
        });
        await using (var db = await DbAsync())
        {
            await db.RoleClaims.Where(c => c.RoleId == signedIn).ExecuteDeleteAsync();
        }

        Assert.Equal(0, (await PreviewAsync(backup, BackupSection.Roles)).OnlyInSystem);
        await RestoreAsync(backup, Request([BackupSection.Roles, BackupSection.Users], preferBackup: true, delete: true));

        await using (var db = await DbAsync())
        {
            Assert.Equal("Signed-in users", (await db.Roles.SingleAsync(r => r.Id == signedIn)).Name);
            Assert.False(await db.RoleClaims.AnyAsync(c => c.RoleId == signedIn));
            Assert.False(await db.UserRoles.AnyAsync(ur => ur.RoleId == signedIn));
            var legacy = await db.Roles.SingleAsync(r => r.Id == "legacy-role");
            Assert.Equal(("Signed-in users (custom)", "SIGNED-IN USERS (CUSTOM)"), (legacy.Name, legacy.NormalizedName));
            Assert.True(await db.RoleClaims.AnyAsync(c => c.RoleId == "legacy-role"));
        }
    }

    [Fact]
    public async Task Restore_that_removes_the_own_account_is_rejected()
    {
        await InitAsync();
        var backup = await CreateAsync(BackupSection.Users);
        var root = await F.CreateUserAsync("root");
        await using (var db = await DbAsync())
        {
            var role = await db.Roles.SingleAsync(r => r.Id == Slotter.Authorization.BuiltInRoles.AdministratorId);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = root.Id, RoleId = role.Id });
            await db.SaveChangesAsync();
        }

        var result = await _backups.RestoreAsync(P(root), backup.FileName, Request([BackupSection.Users], delete: true));

        Assert.Equal(BackupProblem.OwnAccountRemoved, result.Problem);
        await using (var db = await DbAsync())
        {
            Assert.True(await db.Users.AnyAsync(u => u.Id == root.Id));
        }
    }

    [Fact]
    public async Task Backup_without_secrets_creates_accounts_without_password()
    {
        await InitAsync();
        await using (var db = await DbAsync())
        {
            await db.Users.Where(u => u.Id == Jdoe.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.PasswordHash, "hash"));
            await db.Users.Where(u => u.Id == Jdoe.Id || u.Id == Ben.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.CalendarFeedToken, u => "token-" + u.UserName));
        }

        var result = await _backups.CreateAsync(Admin, [BackupSection.Users], withoutSecrets: true);
        Assert.True(result.Succeeded);
        await using (var db = await DbAsync())
        {
            await db.Bookings.ExecuteDeleteAsync();
            await db.Users.Where(u => u.Id == Ben.Id).ExecuteDeleteAsync();
        }

        await RestoreAsync(result.Value!, Request([BackupSection.Users]));

        await using (var db = await DbAsync())
        {
            var ben = await db.Users.SingleAsync(u => u.Id == Ben.Id);
            Assert.Null(ben.PasswordHash);
            Assert.Null(ben.CalendarFeedToken);
            var jdoe = await db.Users.SingleAsync(u => u.Id == Jdoe.Id);
            Assert.Equal(("hash", "token-jdoe"), (jdoe.PasswordHash, jdoe.CalendarFeedToken));
        }
    }

    [Fact]
    public async Task Permissions_are_checked()
    {
        await InitAsync();
        var backup = await CreateAsync(BackupSection.Roles);
        Assert.Equal(BackupProblem.NotPermitted, (await _backups.CreateAsync(P(Jdoe), [BackupSection.Roles], false)).Problem);
        Assert.Equal(BackupProblem.NotPermitted, (await _backups.ListAsync(P(Jdoe))).Problem);
        Assert.Equal(BackupProblem.NotPermitted, (await _backups.DeleteAsync(P(Jdoe), backup.FileName)).Problem);
        Assert.Equal(BackupProblem.NotPermitted, (await _backups.DownloadAsync(P(Jdoe), backup.FileName, null)).Problem);
        Assert.Equal(BackupProblem.NotPermitted, (await _backups.PreviewAsync(P(Jdoe), backup.FileName, [BackupSection.Roles])).Problem);
        Assert.Equal(BackupProblem.NotPermitted, (await _backups.RestoreAsync(P(Jdoe), backup.FileName, Request([BackupSection.Roles]))).Problem);
        Assert.Equal(BackupProblem.NotPermitted, (await _backups.SaveScheduleAsync(P(Jdoe), new BackupSchedule())).Problem);
        Assert.Single((await _backups.ListAsync(Admin)).Value!);
    }

    [Fact]
    public async Task Writes_are_rejected_while_a_restore_runs()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var running = await _backups.BeginMaintenanceAsync(default);
        Assert.NotNull(running);
        Assert.Null(await _backups.BeginMaintenanceAsync(default));
        var e = await Assert.ThrowsAsync<MaintenanceException>(() => Bookings.CreateAsync(P(Jdoe), Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser)));
        Assert.Equal("A restore is running. Try again in a few minutes.", e.Message);
        Assert.Equal(BackupProblem.RestoreRunning,
            (await _backups.RestoreAsync(Admin, (await CreateAsync(BackupSection.Roles)).FileName, Request([BackupSection.Roles]))).Problem);
        await running.DisposeAsync();
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);
    }

    [Fact]
    public async Task Writes_are_rejected_without_waiting_for_the_restore_transaction()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        await using var running = await _backups.BeginMaintenanceAsync(default);
        // The restore's transaction holds the write lock while it runs.
        await using var restore = await DbAsync();
        restore.IgnoreMaintenance = true;
        await using var tx = await restore.Database.BeginTransactionAsync();

        var watch = System.Diagnostics.Stopwatch.StartNew();
        await Assert.ThrowsAsync<MaintenanceException>(() => Bookings.CreateAsync(P(Jdoe), Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser)));
        await Scope.ServiceProvider.GetRequiredService<IEventRecorder>()
            .RecordAsync(new EventRecord(EventLevel.Warning, EventCategory.System, "Probe"));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"Waited {watch.Elapsed}.");
        await using var db = await DbAsync();
        Assert.True(await db.EventLogEntries.AnyAsync(e => e.Type == "Probe"));
    }

    [Fact]
    public async Task New_row_referring_to_a_value_that_is_not_restored_keeps_an_empty_reference()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var material = await CreateOptionAsync("Material", new ResourceOptionValue { Name = "Wood" }, new ResourceOptionValue { Name = "Steel" });
        var wood = material.Values.Single(v => v.Name == "Wood").Id;
        var booking = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        await using (var db = await DbAsync())
        {
            db.Add(new Slotter.Bookings.BookingValue { BookingId = booking, ValueId = wood, OptionName = "Material", ValueName = "Wood" });
            await db.SaveChangesAsync();
        }

        var backup = await CreateAsync();
        await using (var db = await DbAsync())
        {
            await db.Bookings.Where(b => b.Id == booking).ExecuteDeleteAsync();
            await db.Set<ResourceOptionValue>().Where(v => v.Id == wood).ExecuteDeleteAsync();
        }

        // The option conflicts (one value fewer) and keeps the system's values, so "Wood" is not restored.
        await RestoreAsync(backup, Request([BackupSection.Bookings]));
        await using (var db = await DbAsync())
        {
            var value = await db.Set<Slotter.Bookings.BookingValue>().SingleAsync();
            Assert.Equal(("Wood", null), (value.ValueName, value.ValueId));
        }
    }

    [Fact]
    public async Task Preview_names_records_of_other_sections_that_deleting_removes()
    {
        await InitAsync();
        await CreateResourceAsync("Laser cutter");
        var backup = await CreateAsync(BackupSection.Resources);
        var spare = await CreateResourceAsync("Spare printer");
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), spare);
        await BookAsync(Jdoe, At(Monday, "15:00"), At(Monday, "16:00"), spare);

        var preview = await PreviewAsync(backup, BackupSection.Resources);
        Assert.Equal(1, preview.OnlyInSystem);
        Assert.Equal(2, preview.Cascaded![BackupSection.Bookings]);
    }

    [Fact]
    public async Task Reference_to_a_missing_record_fails_preview_and_restore()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var booking = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        var backup = await CreateAsync();
        await RewriteRowsAsync(backup, "Bookings", row => row["ResourceId"] = 999999);
        await using (var db = await DbAsync())
        {
            await db.Bookings.Where(b => b.Id == booking).ExecuteDeleteAsync();
        }

        var preview = await _backups.PreviewAsync(Admin, backup.FileName, [BackupSection.Bookings]);
        Assert.Equal(BackupProblem.RecordFailed, preview.Problem);
        var restore = await _backups.RestoreAsync(Admin, backup.FileName, Request([BackupSection.Bookings]));
        Assert.Equal(BackupProblem.RecordFailed, restore.Problem);
        Assert.Contains("refers to a missing Resources record", restore.Message);
        await using (var db = await DbAsync())
        {
            Assert.Equal(0, await db.Bookings.CountAsync());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Invalid_value_fails_the_restore_and_names_the_record(bool existing)
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var blocked = await BlockAsync(laser, At(Monday, "08:00"), "Maintenance");
        var backup = await CreateAsync(BackupSection.BlockedTimes);
        await RewriteRowsAsync(backup, "BlockedTimes", row =>
        {
            row["Start"] = "not a time";
            row["Reason"] = "Changed";
        });
        if (!existing)
        {
            await using var db = await DbAsync();
            await db.BlockedTimes.Where(b => b.Id == blocked).ExecuteDeleteAsync();
        }

        var result = await _backups.RestoreAsync(Admin, backup.FileName, Request([BackupSection.BlockedTimes], preferBackup: true));
        Assert.Equal(BackupProblem.RecordFailed, result.Problem);
        Assert.Contains("BlockedTimes \"Changed\" cannot be restored", result.Message);
    }

    [Fact]
    public async Task Unknown_files_and_empty_selections_are_rejected()
    {
        await InitAsync();
        Assert.Equal(BackupProblem.NoSections, (await _backups.CreateAsync(Admin, [], false)).Problem);
        Assert.Equal(BackupProblem.NotFound, (await _backups.DeleteAsync(Admin, "slotter-missing.zip")).Problem);
        Assert.Equal(BackupProblem.NotFound, (await _backups.PreviewAsync(Admin, "../etc/passwd", [BackupSection.Roles])).Problem);
        Assert.Equal(BackupProblem.NotFound, (await _backups.RestoreAsync(Admin, "slotter-missing.zip", Request([BackupSection.Roles]))).Problem);
        Assert.Equal(BackupProblem.NotPermitted, (await _backups.UploadAsync(P(Jdoe), new MemoryStream([1, 2, 3]), null)).Problem);
        Assert.Equal(BackupProblem.Damaged, (await _backups.UploadAsync(Admin, new MemoryStream("not a backup"u8.ToArray()), null)).Problem);
        Assert.Empty((await _backups.ListAsync(Admin)).Value!);
    }

    [Fact]
    public async Task Upload_over_the_limit_is_rejected_and_leaves_no_file()
    {
        await InitAsync();
        var options = Scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<BackupOptions>>().Value;
        var limit = options.MaxUploadMegabytes;
        options.MaxUploadMegabytes = 1;
        try
        {
            var result = await _backups.UploadAsync(Admin, new MemoryStream(new byte[1024 * 1024 + 1]), null);
            Assert.Equal(BackupProblem.TooLarge, result.Problem);
            Assert.Empty(System.IO.Directory.Exists(_backups.Directory) ? System.IO.Directory.GetFiles(_backups.Directory) : []);
        }
        finally
        {
            options.MaxUploadMegabytes = limit;
        }
    }

    [Fact]
    public async Task Restore_without_an_active_administrator_is_rejected()
    {
        await InitAsync();
        await using (var db = await DbAsync())
        {
            await db.Users.ExecuteUpdateAsync(u => u.SetProperty(x => x.IsDeactivated, true));
        }

        var backup = await CreateAsync();
        await using (var db = await DbAsync())
        {
            await db.Users.ExecuteUpdateAsync(u => u.SetProperty(x => x.IsDeactivated, false));
        }

        var result = await _backups.RestoreAsSystemAsync(Path.Combine(_backups.Directory, backup.FileName),
            Request([BackupSection.Users], preferBackup: true), default);
        Assert.Equal(BackupProblem.NoAdministrator, result.Problem);
        await using (var db = await DbAsync())
        {
            Assert.False(await db.Users.AnyAsync(u => u.IsDeactivated));
        }
    }

    [Fact]
    public async Task Event_log_entries_are_only_added_and_old_ones_skipped()
    {
        await InitAsync();
        var backup = await CreateAsync(BackupSection.EventLog);
        long count;
        await using (var db = await DbAsync())
        {
            count = await db.EventLogEntries.CountAsync(e => e.Type != EventTypes.System.BackupCreated);
            Assert.True(count > 0);
            await db.EventLogEntries.ExecuteDeleteAsync();
        }

        await RestoreAsync(backup, Request([BackupSection.EventLog], preferBackup: true, delete: true));
        await using (var db = await DbAsync())
        {
            // The restore records its own events (safety backup, restore).
            Assert.Equal(count, await db.EventLogEntries.CountAsync(e => e.Type != EventTypes.System.BackupCreated && e.Type != EventTypes.System.BackupRestored));
        }

        F.Time.SetLocal(Monday.AddDays(100));
        await using (var db = await DbAsync())
        {
            await db.EventLogEntries.ExecuteDeleteAsync();
        }

        Assert.Equal(0, (await PreviewAsync(backup, BackupSection.EventLog)).New);
    }
}
