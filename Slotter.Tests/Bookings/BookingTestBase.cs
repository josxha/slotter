using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.OpeningHours;
using Slotter.Tests.Authorization;
using Slotter.Tests.Bookables;
using static Slotter.Tests.OpeningHours.ScheduleBuilder;

namespace Slotter.Tests.Bookings;

/// <summary>
/// Users "admin" (administrator), "jdoe", "anna" and "ben" (role "Member": book resources), "assistant" (role "Staff": book for others);
/// schedule "Lab" open Monday–Friday 12:00–18:00. The clock starts Monday 2027-01-04 09:00 local time.
/// </summary>
public abstract class BookingTestBase : IDisposable
{
    protected static readonly DateTime Monday = new(2027, 1, 4);

    protected readonly AccessControlFixture F;
    protected readonly IServiceScope Scope;
    protected readonly BookingService Bookings;
    protected readonly ResourceService Resources;
    protected ApplicationUser AdminUser = null!, Jdoe = null!, Anna = null!, Ben = null!, Assistant = null!;
    protected string MemberRole = null!, StaffRole = null!;
    protected int Lab;

    protected BookingTestBase()
    {
        F = new AccessControlFixture();
        Scope = F.Services.CreateScope();
        Bookings = Scope.ServiceProvider.GetRequiredService<BookingService>();
        Resources = Scope.ServiceProvider.GetRequiredService<ResourceService>();
    }

    public void Dispose()
    {
        Scope.Dispose();
        F.Dispose();
        GC.SuppressFinalize(this);
    }

    protected static ClaimsPrincipal P(ApplicationUser user) => AccessControlFixture.Principal(user);

    protected ClaimsPrincipal Admin => P(AdminUser);

    protected static DateTime At(DateTime day, string time) => day + TimeSpan.Parse(time);

    /// <summary>Sets the preferred culture of <paramref name="user"/>.</summary>
    protected Task PreferAsync(ApplicationUser user, string culture) =>
        Scope.ServiceProvider.GetRequiredService<Slotter.Localization.PreferredCultures>().SetAsync(user.Id, culture);

    /// <summary>Runs <paramref name="action"/> with UI culture <paramref name="culture"/>, as a request in that language.</summary>
    protected static async Task<T> InCultureAsync<T>(string culture, Func<Task<T>> action)
    {
        using var scope = Slotter.Localization.CultureScope.Use(System.Globalization.CultureInfo.GetCultureInfo(culture));
        return await action();
    }

    /// <inheritdoc cref="InCultureAsync{T}"/>
    protected static async Task InCultureAsync(string culture, Func<Task> action)
    {
        using var scope = Slotter.Localization.CultureScope.Use(System.Globalization.CultureInfo.GetCultureInfo(culture));
        await action();
    }

    protected async Task InitAsync()
    {
        AdminUser = await F.CreateUserAsync("admin");
        Jdoe = await F.CreateUserAsync("jdoe", "John", "Doe", "jdoe@example.org");
        Anna = await F.CreateUserAsync("anna", "Anna", "Berg", "anna@example.org");
        Ben = await F.CreateUserAsync("ben", email: "ben@example.org");
        Assistant = await F.CreateUserAsync("assistant", "Sam", "Assistant", "assistant@example.org");
        var roles = F.Roles(Scope);
        MemberRole = (await roles.SaveAsync(Admin, null, "Member", [Permissions.BookResources])).Id!;
        StaffRole = (await roles.SaveAsync(Admin, null, "Staff", [Permissions.BookResources, Permissions.BookForOthers, Permissions.ViewBookings])).Id!;
        foreach (var user in new[] { Jdoe, Anna, Ben })
        {
            Assert.True((await roles.AddMemberAsync(Admin, MemberRole, user.Id)).Succeeded);
        }

        Assert.True((await roles.AddMemberAsync(Admin, StaffRole, Assistant.Id)).Succeeded);
        var schedule = new OpeningHoursSchedule { Name = "Lab" }.OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Friday, "12:00", "18:00");
        Lab = (await Scope.ServiceProvider.GetRequiredService<OpeningHoursService>().SaveAsync(Admin, schedule)).Id!.Value;
    }

    protected async Task<int> CreateResourceAsync(string name, Action<Resource>? configure = null)
    {
        var r = ResourceRulesTests.Valid(name, await TestGroups.IdAsync(Scope.ServiceProvider));
        r.DefaultScheduleId = Lab;
        r.BookableByAll = true;
        configure?.Invoke(r);
        var result = await Bookables.TestSets.SaveAsync(Resources, Admin, r);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id!.Value;
    }

    protected async Task<ResourceOption> CreateOptionAsync(string name, params ResourceOptionValue[] values)
    {
        var options = Scope.ServiceProvider.GetRequiredService<ResourceOptionService>();
        var result = await options.SaveAsync(Admin, new ResourceOption { Name = name, Values = values.ToList() });
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return (await options.GetAsync(result.Id!.Value))!;
    }

    protected static BookingRequest Request(ApplicationUser forUser, DateTime start, DateTime end, int resourceId, params int[] valueIds) =>
        new(forUser.Id, start, end, resourceId, valueIds);

    protected async Task<int> BookAsync(ApplicationUser by, BookingRequest request)
    {
        var result = await Bookings.CreateAsync(P(by), request);
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
        return result.Id!.Value;
    }

    protected Task<int> BookAsync(ApplicationUser user, DateTime start, DateTime end, int resourceId) =>
        BookAsync(user, Request(user, start, end, resourceId));

    protected async Task<Booking?> LoadAsync(int id)
    {
        await using var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        return await db.Bookings.AsNoTracking().Include(b => b.Values).Include(b => b.Attributes)
            .FirstOrDefaultAsync(b => b.Id == id);
    }

    /// <summary>Changes the booking as if the form was opened right before (current <see cref="Booking.ChangedAt"/>).</summary>
    protected async Task<BookingResult> ChangeAsync(ApplicationUser by, int id, BookingRequest request) =>
        await Bookings.ChangeAsync(P(by), id, (await LoadAsync(id))?.ChangedAt, request);
}
