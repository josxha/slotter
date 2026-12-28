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
    public async Task Version_1_completion_role_becomes_an_event_completion_role()
    {
        static async IAsyncEnumerable<BackupRecord> Events(BackupSection section)
        {
            await Task.CompletedTask;
            yield return new BackupRecord("Events", new JsonObject { ["Id"] = 7, ["Name"] = "Introduction", ["CompletionRoleId"] = "laser" });
            yield return new BackupRecord("Events", new JsonObject { ["Id"] = 8, ["Name"] = "Talk", ["CompletionRoleId"] = null });
            yield return new BackupRecord("EventQuestions", new JsonObject { ["Id"] = 1 });
        }

        var stream = new MemoryStream();
        await BackupFormat.WriteAsync(stream, Events, [BackupSection.Events], infos =>
            new BackupManifest(1, "0.1.0", Guid.NewGuid(), new DateTime(2030, 1, 14, 8, 0, 0, DateTimeKind.Utc), BackupKind.OneTime, false, infos), default);
        stream.Position = 0;

        var records = await BackupFormat.ReadAsync(stream, [BackupSection.Events], default).Select(r => r.Record).ToListAsync();

        Assert.Equal(["Events", "EventCompletionRoles", "Events", "EventQuestions"], records.Select(r => r.Table));
        Assert.All(records.Where(r => r.Table == "Events"), r => Assert.False(r.Row.ContainsKey("CompletionRoleId")));
        Assert.Equal(7, records[1].Row["EventId"]!.GetValue<int>());
        Assert.Equal("laser", records[1].Row["RoleId"]!.GetValue<string>());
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

    private static async Task<MemoryStream> ZipAsync(params (string Name, string Text)[] entries)
    {
        var stream = new MemoryStream();
        await using (var zip = await ZipArchive.CreateAsync(stream, ZipArchiveMode.Create, true, null, default))
        {
            foreach (var (name, text) in entries)
            {
                await using var writer = new StreamWriter(await zip.CreateEntry(name).OpenAsync(), new UTF8Encoding(false));
                await writer.WriteAsync(text);
            }
        }

        stream.Position = 0;
        return stream;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{ not json")]
    [InlineData("null")]
    [InlineData("{\"formatVersion\": 1}")]
    public async Task Missing_or_invalid_manifest_is_damaged(string? manifest)
    {
        var stream = manifest is null ? await ZipAsync(("other.txt", "x")) : await ZipAsync((BackupFormat.ManifestEntry, manifest));
        var e = await Assert.ThrowsAsync<BackupFormatException>(() => BackupFormat.ReadManifestAsync(stream, default));
        Assert.Equal(BackupProblem.Damaged, e.Problem);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("{\"row\": {}}")]
    public async Task Invalid_record_line_is_damaged(string line)
    {
        var archive = await ArchiveAsync();
        string manifest;
        await using (var zip = await ZipArchive.CreateAsync(archive, ZipArchiveMode.Read, true, null, default))
        {
            using var reader = new StreamReader(await zip.GetEntry(BackupFormat.ManifestEntry)!.OpenAsync());
            manifest = await reader.ReadToEndAsync();
        }

        var stream = await ZipAsync((BackupFormat.ManifestEntry, manifest), (BackupFormat.SectionEntry(BackupSection.Roles), "\n" + line + "\n"));
        var e = await Assert.ThrowsAsync<BackupFormatException>(async () => await BackupFormat.ReadAsync(stream, [BackupSection.Roles], default).ToListAsync());
        Assert.Equal(BackupProblem.Damaged, e.Problem);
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
        Assert.Equal([BackupSection.Roles, BackupSection.Users, BackupSection.Resources, BackupSection.Budgets, BackupSection.Bookings],
            BackupCatalog.WithDependencies([BackupSection.Bookings]));
        var required = BackupCatalog.RequiredBy([BackupSection.Bookings]);
        Assert.Equal([BackupSection.Bookings], required[BackupSection.Users]);
        Assert.Equal([BackupSection.Bookings], required[BackupSection.Budgets]);
        Assert.False(required.ContainsKey(BackupSection.Bookings));
    }

    [Fact]
    public void Waiting_entries_of_version_20_lose_answers_and_budget()
    {
        var upgrade = new WaitingListNoticesUpgrade();
        var waiting = new BackupRecord("EventRegistrations", new JsonObject
        {
            ["Status"] = "Waiting", ["Answers"] = "[{\"Label\":\"Quiz\"}]", ["BudgetId"] = 3, ["BudgetPurpose"] = "Training", ["Fee"] = 20m,
        });
        var row = Assert.Single(upgrade.Upgrade(waiting)).Row;
        Assert.Equal(("[]", (int?)null, (string?)null, 20m),
            (row["Answers"]!.GetValue<string>(), row["BudgetId"]?.GetValue<int>(), row["BudgetPurpose"]?.GetValue<string>(), row["Fee"]!.GetValue<decimal>()));

        var registered = new BackupRecord("EventRegistrations", new JsonObject { ["Status"] = "Registered", ["BudgetId"] = 3 });
        Assert.Same(registered, Assert.Single(upgrade.Upgrade(registered)));
    }

    [Fact]
    public void Bookings_and_registrations_of_version_21_are_confirmed_when_saved()
    {
        var upgrade = new PaymentConfirmationUpgrade();
        string? Confirmed(BackupRecord record) => Assert.Single(upgrade.Upgrade(record)).Row["ConfirmedAt"]?.GetValue<string>();

        Assert.Equal("2030-01-14T08:00:00Z", Confirmed(new BackupRecord("Bookings", new JsonObject { ["CreatedAt"] = "2030-01-14T08:00:00Z" })));
        Assert.Equal("2030-01-14T09:00:00Z",
            Confirmed(new BackupRecord("EventRegistrations", new JsonObject { ["Status"] = "Registered", ["RegisteredAt"] = "2030-01-14T09:00:00Z" })));
        Assert.Equal("2030-01-14T09:00:00Z",
            Confirmed(new BackupRecord("EventRegistrations", new JsonObject { ["Status"] = "Cancelled", ["RegisteredAt"] = "2030-01-14T09:00:00Z" })));
        Assert.Null(Confirmed(new BackupRecord("EventRegistrations", new JsonObject { ["Status"] = "Waiting", ["RegisteredAt"] = "2030-01-14T09:00:00Z" })));
        Assert.Null(Confirmed(new BackupRecord("EventRegistrations", new JsonObject { ["Status"] = "WaitingEnded", ["RegisteredAt"] = "2030-01-14T09:00:00Z" })));

        var other = new BackupRecord("Resources", new JsonObject { ["Id"] = 1 });
        Assert.Same(other, Assert.Single(upgrade.Upgrade(other)));
    }

    [Fact]
    public void Records_of_version_1_are_unchanged_in_version_2()
    {
        var record = new BackupRecord("Resources", new JsonObject { ["Id"] = 1 });
        var upgrade = BackupFormat.Upgrades.Single(u => u.FromVersion == 1);

        Assert.Same(record, Assert.Single(upgrade.Upgrade(record)));
    }

    /// <summary>Version 3 rows have no acceptance columns; they restore as null, so the rows pass unchanged.</summary>
    [Fact]
    public void Version_3_rows_pass_the_legal_confirmations_upgrade_unchanged()
    {
        var upgrade = Assert.Single(BackupFormat.Upgrades, u => u is AddLegalConfirmationsUpgrade);
        var record = new BackupRecord("AspNetUsers", new JsonObject { ["UserName"] = "ben" });

        Assert.Equal(3, upgrade.FromVersion);
        Assert.Same(record, Assert.Single(upgrade.Upgrade(record)));
    }

    [Fact]
    public void Version_4_option_values_get_position_0()
    {
        var upgrade = Assert.Single(BackupFormat.Upgrades, u => u is AddOptionValuePositionUpgrade);
        var value = new BackupRecord("ResourceOptionValues", new JsonObject { ["Id"] = 7, ["Name"] = "PLA" });
        var other = new BackupRecord("Resources", new JsonObject { ["Id"] = 1 });

        Assert.Equal(4, upgrade.FromVersion);
        var upgraded = Assert.Single(upgrade.Upgrade(value));
        Assert.Equal(0, upgraded.Row["Position"]!.GetValue<int>());
        Assert.Equal("PLA", upgraded.Row["Name"]!.GetValue<string>());
        Assert.Null(value.Row["Position"]);
        Assert.Same(other, Assert.Single(upgrade.Upgrade(other)));
    }

    /// <summary>Version 5 has no template tables; its rows pass unchanged and restore without templates.</summary>
    [Fact]
    public void Version_5_rows_pass_the_event_templates_upgrade_unchanged()
    {
        var upgrade = Assert.Single(BackupFormat.Upgrades, u => u is AddEventTemplatesUpgrade);
        var record = new BackupRecord("Events", new JsonObject { ["Id"] = 1 });

        Assert.Equal(5, upgrade.FromVersion);
        Assert.Same(record, Assert.Single(upgrade.Upgrade(record)));
    }

    /// <summary>Version 6 rows have no subscription token; they pass unchanged and restore without a link.</summary>
    [Fact]
    public void Version_6_rows_pass_the_calendar_feed_token_upgrade_unchanged()
    {
        var upgrade = Assert.Single(BackupFormat.Upgrades, u => u is AddCalendarFeedTokenUpgrade);
        var record = new BackupRecord("AspNetUsers", new JsonObject { ["UserName"] = "ben" });

        Assert.Equal(6, upgrade.FromVersion);
        Assert.Same(record, Assert.Single(upgrade.Upgrade(record)));
    }

    /// <summary>Version 7 rows have no preferred culture; they pass unchanged and the account gets one at its next sign-in.</summary>
    [Fact]
    public void Version_7_rows_pass_the_preferred_culture_upgrade_unchanged()
    {
        var upgrade = Assert.Single(BackupFormat.Upgrades, u => u is AddPreferredCultureUpgrade);
        var record = new BackupRecord("AspNetUsers", new JsonObject { ["UserName"] = "ben" });

        Assert.Equal(7, upgrade.FromVersion);
        Assert.Same(record, Assert.Single(upgrade.Upgrade(record)));
    }

    /// <summary>Version 8 rows of translatable content get an empty translation set; other rows pass unchanged.</summary>
    [Fact]
    public void Version_8_rows_get_empty_translations()
    {
        var upgrade = Assert.Single(BackupFormat.Upgrades, u => u is AddContentTranslationsUpgrade);
        var resource = new BackupRecord("Resources", new JsonObject { ["Name"] = "Laser cutter" });
        var user = new BackupRecord("AspNetUsers", new JsonObject { ["UserName"] = "ben" });

        Assert.Equal(8, upgrade.FromVersion);
        var upgraded = Assert.Single(upgrade.Upgrade(resource));
        Assert.Equal("{}", upgraded.Row["Translations"]!.ToJsonString());
        Assert.Equal("Laser cutter", upgraded.Row["Name"]!.GetValue<string>());
        Assert.Same(user, Assert.Single(upgrade.Upgrade(user)));
    }

    [Fact]
    public void Version_8_bookings_get_empty_snapshot_translations()
    {
        var upgrade = Assert.Single(BackupFormat.Upgrades, u => u is AddContentTranslationsUpgrade);

        var booking = Assert.Single(upgrade.Upgrade(new BackupRecord("Bookings", new JsonObject { ["ResourceName"] = "Laser cutter" })));
        var value = Assert.Single(upgrade.Upgrade(new BackupRecord("BookingValues", new JsonObject { ["ValueName"] = "PLA" })));

        Assert.Equal("{}", booking.Row["ResourceNameTranslations"]!.ToJsonString());
        Assert.Null(booking.Row["Translations"]);
        Assert.Equal(("{}", "{}"), (value.Row["OptionNameTranslations"]!.ToJsonString(), value.Row["ValueNameTranslations"]!.ToJsonString()));
    }

    /// <summary>Version 9 booking fields split into a field of the central list and its assignment; other rows pass unchanged.</summary>
    [Fact]
    public void Version_9_booking_fields_become_fields_with_an_assignment()
    {
        var upgrade = Assert.Single(BackupFormat.Upgrades, u => u is SharedBookingFieldsUpgrade);
        var field = new BackupRecord("BookingFields", new JsonObject
        {
            ["Id"] = 7, ["Label"] = "Paid by", ["ResourceId"] = null, ["ResourceGroupId"] = 2, ["Position"] = 3, ["Required"] = true,
        });
        var resource = new BackupRecord("Resources", new JsonObject { ["Id"] = 1 });

        Assert.Equal(9, upgrade.FromVersion);
        var records = upgrade.Upgrade(field).ToList();
        Assert.Equal(["BookingFields", "BookingFieldAssignments"], records.Select(r => r.Table));
        Assert.Equal("""{"Id":7,"Label":"Paid by"}""", records[0].Row.ToJsonString());
        Assert.Equal("""{"Id":7,"FieldId":7,"ResourceId":null,"ResourceGroupId":2,"Position":3,"Required":true}""", records[1].Row.ToJsonString());
        Assert.Same(resource, Assert.Single(upgrade.Upgrade(resource)));
    }

    [Fact]
    public void Version_11_resources_are_marked_for_the_settings_upgrade_and_groups_keep_no_settings()
    {
        var upgrade = Assert.Single(BackupFormat.Upgrades, u => u is AddResourceGroupDefaultsUpgrade);
        var role = new BackupRecord("ResourceRoles", new JsonObject { ["ResourceId"] = 1, ["RoleId"] = "laser", ["Kind"] = "Access" });
        var user = new BackupRecord("AspNetUsers", new JsonObject { ["UserName"] = "ben" });
        var group = new BackupRecord("ResourceGroups", new JsonObject { ["Name"] = "Lasers" });

        Assert.Equal(11, upgrade.FromVersion);
        var resource = Assert.Single(upgrade.Upgrade(new BackupRecord("Resources", new JsonObject { ["Price"] = 5 })));
        Assert.Equal(-1, resource.Row["Overrides"]!.GetValue<int>());
        Assert.False(Assert.Single(upgrade.Upgrade(role)).Row.ContainsKey("Kind"));
        // A matching group keeps its settings on restore; a new one is upgraded after the restore.
        Assert.Same(group, Assert.Single(upgrade.Upgrade(group)));
        Assert.Same(user, Assert.Single(upgrade.Upgrade(user)));
    }

    /// <summary>Version 10 templates lose their responsible user; other rows pass unchanged.</summary>
    [Fact]
    public void Version_10_templates_lose_responsible_user()
    {
        var upgrade = Assert.Single(BackupFormat.Upgrades, u => u is RemoveEventTemplateResponsibleUpgrade);
        var template = new BackupRecord("EventTemplates", new JsonObject { ["Name"] = "Laser cutter introduction", ["ResponsibleUserId"] = "u1" });
        var ev = new BackupRecord("Events", new JsonObject { ["ResponsibleUserId"] = "u1" });

        Assert.Equal(10, upgrade.FromVersion);
        var upgraded = Assert.Single(upgrade.Upgrade(template));
        Assert.False(upgraded.Row.ContainsKey("ResponsibleUserId"));
        Assert.Equal("Laser cutter introduction", upgraded.Row["Name"]!.GetValue<string>());
        Assert.True(template.Row.ContainsKey("ResponsibleUserId"));
        Assert.Same(ev, Assert.Single(upgrade.Upgrade(ev)));
    }

    [Fact]
    public void One_upgrade_per_older_version()
    {
        Assert.Equal(Enumerable.Range(1, BackupFormat.CurrentVersion - 1), BackupFormat.Upgrades.Select(u => u.FromVersion).Order());
    }

    /// <summary>Version 12 options get no display name; fields are named by their label, numbered like the migration within one read.</summary>
    [Fact]
    public void Version_12_fields_are_named_like_the_migration_and_options_get_no_display_name()
    {
        var upgrade = Assert.Single(BackupFormat.Upgrades, u => u is InternalNamesUpgrade);
        var option = new BackupRecord("ResourceOptions", new JsonObject { ["Id"] = 3, ["Name"] = "Material" });
        var resource = new BackupRecord("Resources", new JsonObject { ["Id"] = 1 });
        BackupRecord Field(int id, string label) => new("BookingFields", new JsonObject { ["Id"] = id, ["Label"] = label });

        Assert.Equal(12, upgrade.FromVersion);
        Assert.Equal("""{"Id":3,"Name":"Material","DisplayName":null}""", Assert.Single(upgrade.Upgrade(option)).Row.ToJsonString());
        var names = new[] { Field(7, " Paid by "), Field(8, "paid by"), Field(9, "Paid by (2)") }
            .Select(f => Assert.Single(upgrade.Upgrade(f)).Row)
            .Select(r => (r["Name"]!.GetValue<string>(), r["NormalizedName"]!.GetValue<string>(), r["Label"]!.GetValue<string>()));
        Assert.Equal([("Paid by", "PAID BY", " Paid by "), ("paid by (2)", "PAID BY (2)", "paid by"), ("Paid by (2) (2)", "PAID BY (2) (2)", "Paid by (2)")], names);
        Assert.Same(resource, Assert.Single(upgrade.Upgrade(resource)));

        var fresh = Assert.Single(BackupFormat.Upgrades, u => u is InternalNamesUpgrade);
        Assert.Equal("paid by", Assert.Single(fresh.Upgrade(Field(8, "paid by"))).Row["Name"]!.GetValue<string>());
    }

    [Fact]
    public void Version_17_resources_become_single_resources_with_one_instance()
    {
        var upgrade = Assert.Single(BackupFormat.Upgrades, u => u is ResourceSetsUpgrade);
        var resource = new BackupRecord("Resources", new JsonObject { ["Id"] = 1, ["Instances"] = 4 });
        var booking = new BackupRecord("Bookings", new JsonObject { ["Id"] = 2 });

        Assert.Equal(17, upgrade.FromVersion);
        Assert.Equal("""{"Id":1,"Instances":1,"Kind":0,"SetId":null}""", Assert.Single(upgrade.Upgrade(resource)).Row.ToJsonString());
        Assert.Same(booking, Assert.Single(upgrade.Upgrade(booking)));
    }

    [Fact]
    public void Version_17_blocked_instances_move_to_the_resources_of_the_block()
    {
        var upgrade = Assert.Single(BackupFormat.Upgrades, u => u is ResourceSetsUpgrade);
        var counted = Assert.Single(upgrade.Upgrade(new BackupRecord("BlockedTimes", new JsonObject { ["Id"] = 1, ["Instances"] = 2 })));
        Assert.Single(upgrade.Upgrade(new BackupRecord("BlockedTimes", new JsonObject { ["Id"] = 2, ["Instances"] = null })));

        Assert.Equal("""{"Id":1}""", counted.Row.ToJsonString());
        Assert.Equal("""{"BlockedTimeId":1,"ResourceId":5,"Instances":2}""", Assert.Single(upgrade.Upgrade(
            new BackupRecord("BlockedTimeResources", new JsonObject { ["BlockedTimeId"] = 1, ["ResourceId"] = 5 }))).Row.ToJsonString());
        Assert.Equal("""{"BlockedTimeId":2,"ResourceId":5,"Instances":null}""", Assert.Single(upgrade.Upgrade(
            new BackupRecord("BlockedTimeResources", new JsonObject { ["BlockedTimeId"] = 2, ["ResourceId"] = 5 }))).Row.ToJsonString());
    }

    [Fact]
    public void Field_names_are_cut_to_the_maximum_length_with_their_number()
    {
        var label = new string('x', 98) + " y";
        Assert.Equal(new string('x', 98) + " y", Slotter.Bookings.BookingFieldNames.Unique(label + "zz", new HashSet<string>())[..100]);
        var taken = new HashSet<string> { new string('X', 98) + " Y" };
        Assert.Equal(new string('x', 96) + " (2)", Slotter.Bookings.BookingFieldNames.Unique(label, taken));
    }
}
