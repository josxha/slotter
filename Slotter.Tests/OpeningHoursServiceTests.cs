using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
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
        collection.AddAuthorizationCore();
        collection.AddAppAuthorization(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Authorization:Administrators:0"] = Admin })
            .Build());
        services = collection.BuildServiceProvider();

        using var db = services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContext();
        db.Database.EnsureCreated();
    }

    private OpeningHoursService Service(string? user = Admin) =>
        new(services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>(),
            new FixedAuthenticationStateProvider(user),
            services.GetRequiredService<IAuthorizationService>());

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

        Assert.True(result.Deleted);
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

        Assert.False(result.Deleted);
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

    public void Dispose()
    {
        services.Dispose();
        connection.Dispose();
    }

    private sealed class FixedAuthenticationStateProvider(string? user) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync()
        {
            var identity = user is null
                ? new ClaimsIdentity()
                : new ClaimsIdentity([new Claim(ClaimTypes.Name, user)], "Test");
            return Task.FromResult(new AuthenticationState(new ClaimsPrincipal(identity)));
        }
    }
}
