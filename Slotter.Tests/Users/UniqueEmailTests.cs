using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Slotter.Authentication;
using Slotter.Data;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.Users;

/// <summary>An email belongs to at most one account (user-management "Account field validation", ldap-sign-in).</summary>
public sealed class UniqueEmailTests : IDisposable
{
    private readonly AccessControlFixture _f = new();

    public void Dispose() => _f.Dispose();

    private async Task<IdentityResult> CreateAsync(string userName, string? email)
    {
        using var scope = _f.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return await users.CreateAsync(new ApplicationUser { UserName = userName, Email = email });
    }

    private async Task<ApplicationUser?> SyncLdapAsync(string userName, string? email)
    {
        using var scope = _f.Services.CreateScope();
        var sync = new LdapUserSync(scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), NullLogger<LdapUserSync>.Instance);
        return await sync.CreateOrUpdateAsync(new LdapUserInfo(userName, "Jane", "Doe", email, new Dictionary<string, string?>()));
    }

    private async Task<ApplicationUser> FindAsync(string userName)
    {
        using var scope = _f.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByNameAsync(userName))!;
    }

    [Fact]
    public async Task Email_of_another_account_is_rejected_ignoring_case()
    {
        await _f.CreateUserAsync("ben", email: "ben@example.org");

        var result = await CreateAsync("ben2", "BEN@example.org");

        Assert.Equal([nameof(IdentityErrorDescriber.DuplicateEmail)], result.Errors.Select(e => e.Code));
        Assert.Null(await FindAsync("ben2"));
    }

    [Fact]
    public async Task Changing_to_the_email_of_another_account_is_rejected()
    {
        await _f.CreateUserAsync("ben", email: "ben@example.org");
        await _f.CreateUserAsync("anna", email: "anna@example.org");
        using var scope = _f.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var anna = (await users.FindByNameAsync("anna"))!;

        var result = await users.SetEmailAsync(anna, "Ben@example.org");

        Assert.Equal([nameof(IdentityErrorDescriber.DuplicateEmail)], result.Errors.Select(e => e.Code));
    }

    [Fact]
    public async Task Several_accounts_without_email_are_allowed()
    {
        Assert.True((await CreateAsync("ldap1", null)).Succeeded);
        Assert.True((await CreateAsync("ldap2", null)).Succeeded);
    }

    [Fact]
    public async Task Database_rejects_a_duplicate_email_that_bypasses_the_validator()
    {
        await _f.CreateUserAsync("ben", email: "ben@example.org");
        var anna = await _f.CreateUserAsync("anna", email: "anna@example.org");
        using var scope = _f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var e = await Assert.ThrowsAsync<PostgresException>(() => db.Users.Where(u => u.Id == anna.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.NormalizedEmail, "BEN@EXAMPLE.ORG")));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, e.SqlState);
    }

    [Fact]
    public async Task Concurrent_creates_with_the_same_email_give_one_account_and_a_duplicate_error()
    {
        await _f.CreateUserAsync("setup");
        for (var i = 0; i < 5; i++)
        {
            var results = await Task.WhenAll(CreateAsync($"a{i}", $"race{i}@example.org"), CreateAsync($"b{i}", $"RACE{i}@example.org"));

            Assert.Single(results, r => r.Succeeded);
            Assert.Equal([nameof(IdentityErrorDescriber.DuplicateEmail)], results.Single(r => !r.Succeeded).Errors.Select(e => e.Code));
        }
    }

    [Fact]
    public async Task Ldap_sign_in_keeps_the_stored_email_when_the_directory_email_belongs_to_another_account()
    {
        Assert.NotNull(await SyncLdapAsync("jdoe", "jdoe@example.org"));
        await _f.CreateUserAsync("ben", email: "ben@example.org");

        var user = await SyncLdapAsync("jdoe", "Ben@example.org");

        Assert.NotNull(user);
        Assert.Equal("jdoe@example.org", (await FindAsync("jdoe")).Email);
        Assert.Equal("ben@example.org", (await FindAsync("ben")).Email);
    }

    [Fact]
    public async Task New_ldap_account_with_a_used_email_is_created_without_email()
    {
        await _f.CreateUserAsync("ben", email: "ben@example.org");

        Assert.NotNull(await SyncLdapAsync("jdoe", "ben@example.org"));

        Assert.Null((await FindAsync("jdoe")).Email);
    }

    [Fact]
    public async Task Ldap_directory_without_email_leaves_the_account_without_email()
    {
        Assert.NotNull(await SyncLdapAsync("jdoe", "jdoe@example.org"));

        Assert.NotNull(await SyncLdapAsync("jdoe", null));

        Assert.Null((await FindAsync("jdoe")).Email);
    }

    [Fact]
    public async Task Ldap_email_change_to_a_free_address_is_taken_over()
    {
        Assert.NotNull(await SyncLdapAsync("jdoe", "jdoe@example.org"));

        Assert.NotNull(await SyncLdapAsync("jdoe", "jane.doe@example.org"));

        Assert.Equal("jane.doe@example.org", (await FindAsync("jdoe")).Email);
    }
}
