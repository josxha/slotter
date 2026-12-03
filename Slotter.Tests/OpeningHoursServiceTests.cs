using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.OpeningHours;
using static Slotter.Tests.TestData;

namespace Slotter.Tests;

public sealed class OpeningHoursServiceTests : IDisposable
{
    private const string Admin = "admin@example.com";

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly ServiceProvider services;

    public OpeningHoursServiceTests()
    {
        connection.Open();
        var collection = new ServiceCollection();
        collection.AddLogging();
        collection.AddDbContextFactory<ApplicationDbContext>(o => o.UseSqlite(connection));
        collection.Configure<OpeningHoursOptions>(_ => { });
        collection.AddSingleton<OpeningHoursQueries>();
        collection.AddAuthorizationCore();
        collection.AddAppAuthorization(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Authorization:Administrators:0"] = Admin })
            .Build());
        services = collection.BuildServiceProvider();

        using var db = services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContext();
        db.Database.Migrate(); // exercises the migrations, not only the model
    }

    private OpeningHoursQueries Queries => services.GetRequiredService<OpeningHoursQueries>();

    private Manager Service(string? user = Admin, string? email = null) =>
        new(new OpeningHoursService(services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>(),
            services.GetRequiredService<IAuthorizationService>()), Principal(user, email), Queries);

    private static ClaimsPrincipal Principal(string? user, string? email)
    {
        if (user is null)
        {
            return new ClaimsPrincipal(new ClaimsIdentity());
        }

        var claims = new List<Claim> { new(ClaimTypes.Name, user) };
        if (email is not null)
        {
            claims.Add(new Claim(ClaimTypes.Email, email));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }

    /// <summary>Service bound to one user, plus reads, to keep the tests short.</summary>
    private sealed class Manager(OpeningHoursService service, ClaimsPrincipal user, OpeningHoursQueries queries)
    {
        public Task<bool> CanManageAsync() => service.CanManageAsync(user);
        public Task<SaveResult> SaveAsync(ScheduleInput input) => service.SaveAsync(user, input);
        public Task<DeleteResult> DeleteAsync(int id) => service.DeleteAsync(user, id);
        public Task<List<Schedule>> ListAsync() => queries.ListAsync();
        public Task<Schedule?> GetAsync(int id) => queries.GetAsync(id);

        public async Task<IReadOnlyList<DayHours>?> GetWeekAsync(int id, DateOnly monday) =>
            (await queries.GetWeekAsync(id, monday))?.Days;
    }

    [Fact]
    public async Task Create_ThenWeekShowsWindows()
    {
        var service = Service();

        var result = await service.SaveAsync(LabInput());

        Assert.True(result.Succeeded);
        var week = await service.GetWeekAsync(result.Id!.Value, new DateOnly(2027, 5, 3));
        Assert.Equal(["12:30–18:30", "12:30–18:30", "12:30–18:30", "12:30–18:30", "12:30–15:30", "closed", "closed"],
            week!.Select(Show));
        Assert.Single(await service.ListAsync());
    }

    [Fact]
    public async Task Edit_ReplacesWindowsPeriodsAndOverrides()
    {
        var service = Service();
        var input = LabInput();
        input.Overrides = [new DateOverrideInput { StartDate = new DateOnly(2027, 5, 6), EndDate = new DateOnly(2027, 5, 6), Reason = "Ascension Day" }];
        var id = (await service.SaveAsync(input)).Id!.Value;

        var edit = ScheduleInput.From((await service.GetAsync(id))!);
        edit.Week.Day(DayOfWeek.Friday).Windows = [new WindowInput { Start = "12:30", End = "16:00" }];
        edit.Overrides.Clear();
        var result = await service.SaveAsync(edit);

        Assert.True(result.Succeeded);
        var week = await service.GetWeekAsync(id, new DateOnly(2027, 5, 3));
        Assert.Equal("12:30–18:30", Show(week![3]));
        Assert.Equal("12:30–16:00", Show(week[4]));
    }

    [Fact]
    public async Task DuplicateName_IsRejected()
    {
        var service = Service();
        await service.SaveAsync(LabInput());

        var second = LabInput();
        second.Name = "LAB";
        var result = await service.SaveAsync(second);

        Assert.False(result.Succeeded);
        Assert.Equal("OpeningHours_Error_NameInUse", Assert.Single(result.Errors).Key);
    }

    [Fact]
    public async Task ConcurrentEdit_SecondSaveIsRejected()
    {
        var service = Service();
        var id = (await service.SaveAsync(LabInput())).Id!.Value;
        var first = ScheduleInput.From((await service.GetAsync(id))!);
        var second = ScheduleInput.From((await service.GetAsync(id))!);

        first.Description = "first";
        second.Description = "second";

        Assert.True((await service.SaveAsync(first)).Succeeded);
        var result = await service.SaveAsync(second);

        Assert.Equal("OpeningHours_Error_Conflict", Assert.Single(result.Errors).Key);
        Assert.Equal("first", (await service.GetAsync(id))!.Description);
    }

    [Fact]
    public async Task Delete_Unused_RemovesScheduleWithChildren()
    {
        var service = Service();
        var input = LabInput();
        input.SeasonalPeriods = [new SeasonalPeriodInput { Name = "Summer", StartDate = new DateOnly(2027, 8, 1), EndDate = new DateOnly(2027, 9, 30) }];
        input.Overrides = [new DateOverrideInput { StartDate = new DateOnly(2027, 5, 6), EndDate = new DateOnly(2027, 5, 6) }];
        var id = (await service.SaveAsync(input)).Id!.Value;

        var result = await service.DeleteAsync(id);

        Assert.Equal(DeleteStatus.Deleted, result.Status);
        Assert.Empty(await service.ListAsync());
        await using var db = await services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        Assert.Empty(db.Set<SeasonalPeriod>());
        Assert.Empty(db.Set<DateOverride>());
    }

    [Fact]
    public async Task Delete_Parent_IsRejectedAndNamesChild()
    {
        var service = Service();
        var building = new ScheduleInput { Name = "University building" };
        var buildingId = (await service.SaveAsync(building)).Id!.Value;
        var lab = LabInput();
        lab.ParentId = buildingId;
        await service.SaveAsync(lab);

        var result = await service.DeleteAsync(buildingId);

        Assert.Equal(DeleteStatus.InUse, result.Status);
        Assert.Equal(["Lab"], result.UsedBySchedules);
        Assert.Equal(2, (await service.ListAsync()).Count);
    }

    [Fact]
    public async Task ParentLimitation_IsAppliedInWeek()
    {
        var service = Service();
        var building = new ScheduleInput { Name = "University building" };
        foreach (var day in building.Week.Days.Where(d => MonFri.Contains(d.Day)))
        {
            day.Open = true;
            day.Windows = [new WindowInput { Start = "07:00", End = "20:00" }];
        }

        building.Overrides = [new DateOverrideInput { StartDate = new DateOnly(2027, 5, 6), EndDate = new DateOnly(2027, 5, 6), Reason = "Ascension Day" }];
        var buildingId = (await service.SaveAsync(building)).Id!.Value;
        var lab = LabInput();
        lab.ParentId = buildingId;
        lab.Week.Day(DayOfWeek.Monday).Windows = [new WindowInput { Start = "18:00", End = "21:00" }];

        var result = await service.SaveAsync(lab);

        Assert.True(result.Succeeded);
        Assert.Single(result.Warnings);
        var week = await service.GetWeekAsync(result.Id!.Value, new DateOnly(2027, 5, 3));
        Assert.Equal("18:00–20:00", Show(week![0]));
        Assert.Equal(HoursSource.Parent, week[3].Source);
        Assert.Equal("Ascension Day", week[3].Reason);
    }

    [Theory]
    [InlineData("user@example.com")]
    [InlineData(null)]
    public async Task Changes_WithoutPermission_AreDenied(string? user)
    {
        var id = (await Service().SaveAsync(LabInput())).Id!.Value;
        var service = Service(user);

        Assert.False(await service.CanManageAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SaveAsync(LabInput()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.DeleteAsync(id));
        Assert.NotNull(await service.GetWeekAsync(id, new DateOnly(2027, 5, 3)));
    }

    [Fact]
    public async Task Save_AfterDeleteByOtherUser_IsRejectedWithMessage()
    {
        var service = Service();
        var id = (await service.SaveAsync(LabInput())).Id!.Value;
        var edit = ScheduleInput.From((await service.GetAsync(id))!);
        await service.DeleteAsync(id);

        edit.Description = "late change";
        var result = await service.SaveAsync(edit);

        Assert.Equal("OpeningHours_Error_Deleted", Assert.Single(result.Errors).Key);
        Assert.Empty(await service.ListAsync());
    }

    [Fact]
    public async Task Delete_AlreadyDeleted_ReturnsNotFound()
    {
        var service = Service();
        var id = (await service.SaveAsync(LabInput())).Id!.Value;
        await service.DeleteAsync(id);

        Assert.Equal(DeleteStatus.NotFound, (await service.DeleteAsync(id)).Status);
    }

    [Fact]
    public async Task Delete_ForeignKeyViolation_ReportsInUse()
    {
        // Simulates the race: a child is inserted while foreign keys are off, so the pre-check is bypassed
        // only by the database constraint check on delete.
        var service = Service();
        var parentId = (await service.SaveAsync(new ScheduleInput { Name = "Parent" })).Id!.Value;
        var lab = LabInput();
        lab.ParentId = parentId;
        await service.SaveAsync(lab);
        var opening = new OpeningHoursService(services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>(),
            new RacingAuthorizationService(connection, parentId));

        var result = await opening.DeleteAsync(Principal(Admin, null), parentId);

        // The failed statement also rolls back the trigger's re-attachment, so only status and survival are checked.
        Assert.Equal(DeleteStatus.InUse, result.Status);
        Assert.NotNull(await Queries.GetAsync(parentId));
    }

    [Fact]
    public async Task IsOpen_UsesConfiguredTimeZone()
    {
        var id = (await Service().SaveAsync(LabInput())).Id!.Value;

        Assert.True(await Queries.IsOpenAsync(id, new DateTimeOffset(2027, 5, 3, 10, 30, 0, TimeSpan.Zero))); // 12:30 CEST
        Assert.False(await Queries.IsOpenAsync(id, new DateTimeOffset(2027, 5, 3, 10, 29, 0, TimeSpan.Zero)));
    }

    [Fact]
    public async Task Administrator_IsMatchedByUserNameOnly_NotByEmailClaim()
    {
        // A local account that claims an administrator's email but has another user name.
        var impostor = Service("someone-else", Admin);

        Assert.False(await impostor.CanManageAsync());
        Assert.True(await Service(Admin.ToUpperInvariant()).CanManageAsync());
    }

    public void Dispose()
    {
        services.Dispose();
        connection.Dispose();
    }

    /// <summary>Allows everything and, on the permission check of a delete, removes the parent's children from the
    /// pre-check by temporarily pointing them elsewhere, then restores them: the delete then hits the foreign key.</summary>
    private sealed class RacingAuthorizationService(SqliteConnection connection, int parentId) : IAuthorizationService
    {
        private int calls;

        public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, IEnumerable<IAuthorizationRequirement> requirements) =>
            Task.FromResult(AuthorizationResult.Success());

        public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, string policyName)
        {
            if (calls++ == 0)
            {
                // Hide the child from the "children" query by detaching it, and re-attach it with a trigger that
                // runs right before the delete statement.
                Execute($"UPDATE Schedules SET ParentId = NULL WHERE ParentId = {parentId}");
                Execute($"CREATE TEMP TRIGGER reattach BEFORE DELETE ON Schedules WHEN OLD.Id = {parentId} " +
                        $"BEGIN UPDATE Schedules SET ParentId = {parentId} WHERE Name = 'Lab'; END");
            }

            return Task.FromResult(AuthorizationResult.Success());
        }

        private void Execute(string sql)
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }
    }
}
