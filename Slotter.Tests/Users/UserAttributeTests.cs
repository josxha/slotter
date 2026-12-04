using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Slotter.Authentication;
using Slotter.Configuration;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Tests.Authorization;
using Slotter.Users;

namespace Slotter.Tests.Users;

public sealed class UserAttributeRulesTests
{
    private static UserAttributeDefinition Def(string key, string label = "Label", int max = 256) => new() { Key = key, Label = label, MaxLength = max };

    [Theory]
    [InlineData("student-number", true)]
    [InlineData("a", true)]
    [InlineData("Student", false)]
    [InlineData("1st", false)]
    [InlineData("with_underscore", false)]
    [InlineData("", false)]
    public void Key_format(string key, bool valid) => Assert.Equal(valid, UserAttributeRules.IsValidKey(key));

    [Fact]
    public void Valid_definitions_have_no_errors() =>
        Assert.Empty(UserAttributeRules.Validate([Def("student-number"), Def("department")]));

    [Fact]
    public void Errors_name_the_attribute()
    {
        var errors = UserAttributeRules.Validate([Def("x"), Def("x"), Def("Bad"), Def("y", label: " "), Def("z", max: 0), Def("w", max: 1025)]);

        Assert.Contains(errors, e => e.Contains("\"x\"") && e.Contains("more than once"));
        Assert.Contains(errors, e => e.Contains("\"Bad\""));
        Assert.Contains(errors, e => e.Contains("\"y\"") && e.Contains("Label"));
        Assert.Contains(errors, e => e.Contains("\"z\"") && e.Contains("MaxLength"));
        Assert.Contains(errors, e => e.Contains("\"w\"") && e.Contains("MaxLength"));
    }

    [Fact]
    public void Unknown_mapping_keys_are_listed() =>
        Assert.Equal(["other"], UserAttributeRules.UnknownKeys(["student-number", "other"], [Def("student-number")]));

    [Fact]
    public void Label_uses_culture_then_language_then_default()
    {
        var d = new UserAttributeDefinition { Key = "student-number", Label = "Student number", Labels = new() { ["de"] = "Matrikelnummer", ["de-CH"] = "Matrikel-Nr." } };

        Assert.Equal("Matrikel-Nr.", d.LabelFor(CultureInfo.GetCultureInfo("de-CH")));
        Assert.Equal("Matrikelnummer", d.LabelFor(CultureInfo.GetCultureInfo("de-AT")));
        Assert.Equal("Student number", d.LabelFor(CultureInfo.GetCultureInfo("en-US")));
    }

    [Fact]
    public void Configuration_binds_and_fails_on_invalid_definitions()
    {
        static ServiceProvider Build(Dictionary<string, string?> values) =>
            new ServiceCollection().AddAppSettings(new ConfigurationBuilder().AddInMemoryCollection(values).Build()).BuildServiceProvider();

        using var ok = Build(new()
        {
            ["Users:Attributes:0:Key"] = "student-number",
            ["Users:Attributes:0:Label"] = "Student number",
            ["Users:Attributes:0:Labels:de"] = "Matrikelnummer",
            ["Users:Attributes:0:EditableByUser"] = "true",
            ["Ldap:AttributeMapping:Attributes:student-number"] = "employeeNumber",
        });
        var d = ok.GetRequiredService<IOptions<UserAttributeOptions>>().Value.Attributes.Single();
        Assert.Equal(("student-number", "Matrikelnummer", true, 256), (d.Key, d.Labels["de"], d.EditableByUser, d.MaxLength));
        Assert.Equal("employeeNumber", ok.GetRequiredService<IOptions<LdapOptions>>().Value.AttributeMapping.Attributes["student-number"]);

        using var duplicate = Build(new()
        {
            ["Users:Attributes:0:Key"] = "x", ["Users:Attributes:0:Label"] = "X",
            ["Users:Attributes:1:Key"] = "x", ["Users:Attributes:1:Label"] = "X",
        });
        var e = Assert.Throws<OptionsValidationException>(() => duplicate.GetRequiredService<IOptions<UserAttributeOptions>>().Value);
        Assert.Contains("\"x\"", e.Message);

        using var unknownMapping = Build(new() { ["Ldap:AttributeMapping:Attributes:student-number"] = "employeeNumber" });
        Assert.Throws<OptionsValidationException>(() => unknownMapping.GetRequiredService<IOptions<LdapOptions>>().Value);
    }
}

public sealed class UserAttributeTests : IDisposable
{
    private const string Password = "Secret-123";
    private readonly AccessControlFixture _f = new();
    private readonly IServiceScope _scope;
    private readonly UserAdminService _service;
    private ApplicationUser _admin = null!;

    public UserAttributeTests()
    {
        _scope = _f.Services.CreateScope();
        _service = _scope.ServiceProvider.GetRequiredService<UserAdminService>();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _f.Dispose();
    }

    private ClaimsPrincipal Admin => AccessControlFixture.Principal(_admin);

    private async Task InitAsync() => _admin = await _f.CreateUserAsync("admin", email: "admin@example.org");

    private static UserInput Input(string userName, Dictionary<string, string?>? attributes) => new()
    {
        UserName = userName, Email = $"{userName}@example.org", Attributes = attributes,
    };

    private async Task<string> CreateAsync(string userName, Dictionary<string, string?>? attributes = null)
    {
        var result = await _service.CreateAsync(Admin, Input(userName, attributes), Password);
        Assert.True(result.Succeeded, string.Join(", ", result.Issues.Select(i => i.Code + i.Field)));
        return result.Id!;
    }

    private async Task<Dictionary<string, string>> StoredAsync(string userId)
    {
        using var scope = _f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.UserAttributeValues.Where(v => v.UserId == userId).ToDictionaryAsync(v => v.Key, v => v.Value);
    }

    private async Task<ApplicationUser> LdapUserAsync(string userName)
    {
        using var scope = _f.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = userName, Email = $"{userName}@example.org", LoginMethod = LoginMethod.Ldap };
        Assert.True((await users.CreateAsync(user)).Succeeded);
        return user;
    }

    [Fact]
    public async Task Admin_sets_changes_and_clears_values()
    {
        await InitAsync();
        var ben = await CreateAsync("ben", new() { ["student-number"] = " 12345 ", ["department"] = "" });
        Assert.Equal(new Dictionary<string, string> { ["student-number"] = "12345" }, await StoredAsync(ben));
        Assert.Equal("12345", (await _service.GetAsync(Admin, ben))!.Input.Attributes!["student-number"]);

        var update = Input("ben", new() { ["student-number"] = "", ["department"] = "Physics" });
        Assert.True((await _service.UpdateAsync(Admin, ben, update)).Succeeded);

        Assert.Equal(new Dictionary<string, string> { ["department"] = "Physics" }, await StoredAsync(ben));
        var changed = (await _f.EventsAsync()).Last(e => e.Type == EventTypes.Authentication.AccountChanged);
        Assert.Equal("attr:student-number, attr:department", changed.Details[EventDetailKeys.Fields]);
    }

    [Fact]
    public async Task Null_attributes_leave_values_unchanged()
    {
        await InitAsync();
        var ben = await CreateAsync("ben", new() { ["student-number"] = "12345" });
        var update = Input("ben", null);
        update.FirstName = "Ben";

        Assert.True((await _service.UpdateAsync(Admin, ben, update)).Succeeded);
        Assert.Equal("12345", (await StoredAsync(ben))["student-number"]);
    }

    [Fact]
    public async Task Too_long_unknown_and_required_values_are_rejected_at_the_field()
    {
        await InitAsync();
        _f.Attributes.Attributes.Single(d => d.Key == "department").Required = true;

        var result = await _service.CreateAsync(Admin, Input("ben", new() { ["student-number"] = "12345678901", ["nope"] = "x" }), Password);

        Assert.Contains(new UserIssue(UserIssueCodes.AttributeTooLong, "attr:student-number"), result.Issues);
        Assert.Contains(new UserIssue(UserIssueCodes.AttributeUnknown, "attr:nope"), result.Issues);
        Assert.Contains(new UserIssue(UserIssueCodes.AttributeRequired, "attr:department"), result.Issues);
        Assert.Null(result.Id);
    }

    [Fact]
    public async Task Update_checks_required_only_for_given_keys()
    {
        await InitAsync();
        var ben = await CreateAsync("ben");
        _f.Attributes.Attributes.Single(d => d.Key == "department").Required = true;

        Assert.True((await _service.UpdateAsync(Admin, ben, Input("ben", new() { ["student-number"] = "1" }))).Succeeded);
        Assert.Equal(new UserIssue(UserIssueCodes.AttributeRequired, "attr:department"),
            (await _service.UpdateAsync(Admin, ben, Input("ben", new() { ["department"] = " " }))).Issues.Single());

        var profile = _scope.ServiceProvider.GetRequiredService<UserProfileService>();
        var user = (await _f.Services.CreateScope().ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(ben))!;
        Assert.True((await profile.UpdateOwnAttributesAsync(user, new Dictionary<string, string?> { ["employee-id"] = "7" })).Succeeded);
        Assert.Equal(UserIssueCodes.AttributeRequired,
            (await profile.UpdateOwnAttributesAsync(user, new Dictionary<string, string?> { ["department"] = null })).Issues.Single().Code);
    }

    [Fact]
    public async Task Sourced_values_are_read_only_for_admins()
    {
        await InitAsync();
        var jdoe = await LdapUserAsync("jdoe");

        var sourced = await _service.UpdateAsync(Admin, jdoe.Id, Input("jdoe", new() { ["employee-id"] = "1" }));
        Assert.Equal(new UserIssue(UserIssueCodes.AttributeSourced, "attr:employee-id"), sourced.Issues.Single());

        // Attributes without a source stay editable on directory accounts.
        Assert.True((await _service.UpdateAsync(Admin, jdoe.Id, Input("jdoe", new() { ["student-number"] = "4711" }))).Succeeded);
        Assert.Equal("4711", (await StoredAsync(jdoe.Id))["student-number"]);
    }

    [Fact]
    public async Task Undefined_values_are_hidden_kept_and_deleted_with_the_account()
    {
        await InitAsync();
        var ben = await CreateAsync("ben", new() { ["student-number"] = "12345" });
        var definition = _f.Attributes.Attributes.Single(d => d.Key == "student-number");

        _f.Attributes.Attributes.Remove(definition);
        Assert.Empty((await _service.GetAsync(Admin, ben))!.Input.Attributes!);
        Assert.Empty((await _service.ListAsync(Admin, "12345", UserStatusFilter.All, 0)).Items);

        _f.Attributes.Attributes.Add(definition);
        Assert.Equal("12345", (await _service.GetAsync(Admin, ben))!.Input.Attributes!["student-number"]);

        Assert.True((await _service.DeleteAsync(Admin, ben, false)).Succeeded);
        Assert.Empty(await StoredAsync(ben));
    }

    [Fact]
    public async Task Search_matches_attribute_values()
    {
        await InitAsync();
        await CreateAsync("ben", new() { ["student-number"] = "12345" });
        await CreateAsync("carla");

        Assert.Equal(["ben"], (await _service.ListAsync(Admin, "2345", UserStatusFilter.All, 0)).Items.Select(i => i.UserName));
    }

    [Fact]
    public async Task User_edits_only_attributes_editable_by_the_user()
    {
        await InitAsync();
        var profile = _scope.ServiceProvider.GetRequiredService<UserProfileService>();
        var ben = await CreateAsync("ben", new() { ["student-number"] = "12345" });
        var user = (await _f.Services.CreateScope().ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(ben))!;

        var own = await profile.GetOwnAttributesAsync(user);
        Assert.Equal([("student-number", "12345", false), ("department", null, true), ("employee-id", null, true)],
            own.Select(a => (a.Definition.Key, a.Value, a.Editable)));

        Assert.Equal(UserIssueCodes.AttributeReadOnly,
            (await profile.UpdateOwnAttributesAsync(user, new Dictionary<string, string?> { ["student-number"] = "1" })).Issues.Single().Code);
        Assert.True((await profile.UpdateOwnAttributesAsync(user, new Dictionary<string, string?> { ["department"] = "Physics" })).Succeeded);

        Assert.Equal("Physics", (await StoredAsync(ben))["department"]);
        var changed = (await _f.EventsAsync()).Last(e => e.Type == EventTypes.Authentication.AccountChanged);
        Assert.Equal(("ben", "ben", "attr:department"), (changed.ActorName, changed.SubjectName, changed.Details[EventDetailKeys.Fields]));
    }

    [Fact]
    public async Task Sourced_attributes_are_not_editable_by_the_user()
    {
        var profile = _scope.ServiceProvider.GetRequiredService<UserProfileService>();
        var jdoe = await LdapUserAsync("jdoe");

        Assert.False((await profile.GetOwnAttributesAsync(jdoe)).Single(a => a.Definition.Key == "employee-id").Editable);
        Assert.Equal(UserIssueCodes.AttributeReadOnly,
            (await profile.UpdateOwnAttributesAsync(jdoe, new Dictionary<string, string?> { ["employee-id"] = "1" })).Issues.Single().Code);
    }

    [Fact]
    public void Registration_shows_and_requires_user_editable_attributes()
    {
        var profile = _scope.ServiceProvider.GetRequiredService<UserProfileService>();
        _f.Attributes.Attributes.Single(d => d.Key == "department").Required = true;

        Assert.Equal(["department", "employee-id"], profile.RegistrationAttributes.Select(d => d.Key));
        Assert.Equal(new UserIssue(UserIssueCodes.AttributeRequired, "attr:department"),
            profile.ValidateRegistration(new Dictionary<string, string?> { ["department"] = " " }).Single());
        Assert.Empty(profile.ValidateRegistration(new Dictionary<string, string?> { ["department"] = "Physics" }));
    }

    [Fact]
    public async Task Ldap_sync_sets_and_clears_mapped_values()
    {
        async Task SyncAsync(string? employeeId)
        {
            using var scope = _f.Services.CreateScope();
            var sync = new LdapUserSync(scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
                scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), NullLogger<LdapUserSync>.Instance);
            Assert.NotNull(await sync.CreateOrUpdateAsync(new LdapUserInfo("jdoe", "Jane", "Doe", "jdoe@example.org",
                new Dictionary<string, string?> { ["employee-id"] = employeeId })));
        }

        await SyncAsync("4711");
        var id = (await _f.Services.CreateScope().ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByNameAsync("jdoe"))!.Id;
        Assert.Equal("4711", (await StoredAsync(id))["employee-id"]);

        await SyncAsync(null);
        Assert.Empty(await StoredAsync(id));
    }
}

/// <summary>Migration <c>AddUserAttributes</c> on data of the previous schema.</summary>
public sealed class UserAttributeMigrationTests
{
    [Fact]
    public async Task Drops_office_and_title_and_clears_phone()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        var migrator = db.GetService<IMigrator>();
        var migrations = db.Database.GetMigrations().ToList();
        var target = migrations.Single(m => m.EndsWith("_AddUserAttributes", StringComparison.Ordinal));
        await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1]);

        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO AspNetUsers (Id, UserName, PhoneNumber, Office, Title, LoginMethod, IsDeactivated, EmailConfirmed, PhoneNumberConfirmed,
                TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
            VALUES ('1', 'ben', '+49 1', 'A 101', 'Dr.', 'Password', 0, 1, 0, 0, 0, 0);
            """);
        await migrator.MigrateAsync(target);

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT group_concat(name) FROM pragma_table_info('AspNetUsers')";
        var columns = (string)(await command.ExecuteScalarAsync())!;
        Assert.DoesNotContain("Office", columns);
        Assert.DoesNotContain("Title", columns);
        command.CommandText = "SELECT PhoneNumber FROM AspNetUsers WHERE Id = '1'";
        Assert.IsType<DBNull>(await command.ExecuteScalarAsync());
    }
}
