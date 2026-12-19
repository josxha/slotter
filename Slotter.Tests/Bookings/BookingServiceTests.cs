using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.OpeningHours;
using Slotter.Tests.OpeningHours;
using Slotter.Users;

namespace Slotter.Tests.Bookings;

public sealed class BookingServiceTests() : BookingTestBase
{
    private static List<BookingProblemCode> Codes(BookingResult r) => r.Problems.Select(p => p.Code).ToList();

    [Fact]
    public async Task Booking_with_option_value()
    {
        await InitAsync();
        var material = await CreateOptionAsync("Material", new ResourceOptionValue { Name = "PLA", Price = 0.5m });
        var printer = await CreateResourceAsync("Prusa MK4", r =>
        {
            r.Price = 1m;
            r.Options.Add(new ResourceOptionAssignment { OptionId = material.Id });
        });
        var laser = await CreateResourceAsync("Laser cutter");
        var pla = material.Values.Single().Id;

        var id = await BookAsync(Jdoe, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:30"), printer, pla) with { Note = "First print" });
        var other = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:30"), laser);

        var booking = (await LoadAsync(id))!;
        Assert.Equal((Jdoe.Id, Jdoe.Id, "First print", "en"), (booking.UserId, booking.BookedById, booking.Note, booking.Culture));
        Assert.Equal((printer, "Prusa MK4"), (booking.ResourceId, booking.ResourceName));
        var value = booking.Values.Single();
        Assert.Equal(("Material", "PLA", 0.5m, (int?)pla), (value.OptionName, value.ValueName, value.Price, value.ValueId));
        Assert.Empty((await LoadAsync(other))!.Values);
    }

    [Fact]
    public async Task Missing_resource_and_note_too_long_are_rejected()
    {
        await InitAsync();
        var request = Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), 999) with { Note = new string('x', 2001) };

        var result = await Bookings.CreateAsync(P(Jdoe), request);

        Assert.Contains(new BookingProblem(BookingProblemCode.ResourceNotFound, Field: BookingFields.Resource), result.Problems);
        Assert.Contains(new BookingProblem(BookingProblemCode.NoteTooLong, Field: BookingFields.Note, Count: 2000), result.Problems);
        Assert.Empty(await CountBookingsAsync());
    }

    [Fact]
    public async Task Resource_violates_a_rule_nothing_is_saved()
    {
        await InitAsync();
        var laserRole = (await F.Roles(Scope).SaveAsync(Admin, null, "Laser", [])).Id!;
        var laser = await CreateResourceAsync("Laser cutter", r =>
        {
            r.BookableByAll = false;
            r.Roles.Add(new ResourceRole { RoleId = laserRole, Kind = ResourceRoleKind.Access });
        });

        var result = await Bookings.CreateAsync(P(Jdoe), Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser));

        var problem = Assert.Single(result.Problems);
        Assert.Equal((BookingProblemCode.ResourceRule, "Laser cutter", BookingViolation.NoAccess), (problem.Code, problem.Resource, problem.Issue!.Violation));
        Assert.Empty(await CountBookingsAsync());
    }

    [Fact]
    public async Task Start_in_an_ended_slot_rejected_running_slot_allowed()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.SlotMinutes = 30);
        var printer = await CreateResourceAsync("Prusa MK4", r => r.SlotMinutes = 60);
        F.Time.SetLocal(At(Monday, "13:40"));

        var ended = await Bookings.CreateAsync(P(Jdoe), Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser));
        var hourSlot = await Bookings.CreateAsync(P(Jdoe), Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), printer));
        var running = await Bookings.CreateAsync(P(Jdoe), Request(Jdoe, At(Monday, "13:30"), At(Monday, "14:00"), laser));

        Assert.Equal([BookingProblemCode.StartInPast], Codes(ended));
        Assert.True(hourSlot.Succeeded, string.Join(", ", hourSlot.Problems));
        Assert.True(running.Succeeded, string.Join(", ", running.Problems));
    }

    [Fact]
    public async Task Check_of_an_unknown_resource_or_empty_interval_has_no_price()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");

        var unknown = await Bookings.CheckAsync(P(Jdoe), Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser + 1000));
        var empty = await Bookings.CheckAsync(P(Jdoe), Request(Jdoe, At(Monday, "13:00"), At(Monday, "13:00"), laser));

        Assert.Contains(unknown.Problems, p => p.Code == BookingProblemCode.ResourceNotFound);
        Assert.Null(unknown.Line);
        Assert.Equal(0m, unknown.Total);
        Assert.False(empty.Succeeded);
        Assert.Equal((laser, 0m), (empty.Line!.ResourceId, empty.Line.Price));
    }

    [Fact]
    public async Task Resource_already_booked_adjacent_booking_saved()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);

        var check = await Bookings.CheckAsync(P(Anna), Request(Anna, At(Monday, "13:30"), At(Monday, "14:30"), laser));
        var result = await Bookings.CreateAsync(P(Anna), Request(Anna, At(Monday, "13:30"), At(Monday, "14:30"), laser));

        var expected = new BookingProblem(BookingProblemCode.Conflict, "Laser cutter", Field: BookingFields.Interval,
            From: At(Monday, "13:00"), To: At(Monday, "14:00"));
        Assert.Equal([expected], check.Problems);
        Assert.Equal([expected], result.Problems);
        await BookAsync(Anna, At(Monday, "14:00"), At(Monday, "15:00"), laser);
    }

    [Fact]
    public async Task Second_instance_free()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Prusa MK4", r => r.Instances = 2);
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), printer);
        await BookAsync(Anna, At(Monday, "13:00"), At(Monday, "14:00"), printer);

        var third = await Bookings.CreateAsync(P(Ben), Request(Ben, At(Monday, "13:30"), At(Monday, "14:00"), printer));
        Assert.Equal([BookingProblemCode.Conflict], Codes(third));
    }

    [Fact]
    public async Task Price_with_material_and_later_price_change()
    {
        await InitAsync();
        var material = await CreateOptionAsync("Material", new ResourceOptionValue { Name = "PLA", Price = 0.5m });
        var printer = await CreateResourceAsync("Prusa MK4", r =>
        {
            r.Price = 1m;
            r.Options.Add(new ResourceOptionAssignment { OptionId = material.Id });
        });
        var request = Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:30"), printer, material.Values[0].Id);

        var check = await Bookings.CheckAsync(P(Jdoe), request);
        var id = await BookAsync(Jdoe, request);
        material.Values[0].Price = 0.8m;
        Assert.True((await Scope.ServiceProvider.GetRequiredService<ResourceOptionService>().SaveAsync(Admin, material)).Succeeded);

        Assert.Equal((1.5m, 2.25m), (check.Line!.Rates.PerHour, check.Total));
        var booking = (await LoadAsync(id))!;
        Assert.Equal((1.5m, 2.25m), (booking.PricePerHour, booking.Total));
    }

    [Fact]
    public async Task Prices_per_hour_and_per_day_are_stored_and_kept_after_price_changes()
    {
        await InitAsync();
        var thread = new ResourceOptionValue { Name = "Thread", Price = 0.5m, PriceUnit = PriceUnit.Hour };
        var lending = new ResourceOptionValue { Name = "Lending", Price = 48m, PriceUnit = PriceUnit.Day, PriceMode = PriceMode.Replaces };
        var material = await CreateOptionAsync("Material", thread);
        var type = await CreateOptionAsync("Booking type", lending);
        var machine = await CreateResourceAsync("Sewing machine", r =>
        {
            (r.Price, r.PriceUnit) = (24m, PriceUnit.Day);
            r.Options.Add(new ResourceOptionAssignment { OptionId = material.Id });
            r.Options.Add(new ResourceOptionAssignment { OptionId = type.Id });
        });
        var request = Request(Jdoe, At(Monday, "13:00"), At(Monday, "15:00"), machine, material.Values[0].Id);

        var check = await Bookings.CheckAsync(P(Jdoe), request);
        var id = await BookAsync(Jdoe, request);

        Assert.Equal((new PriceRates(0.5m, 24m), 3m), (check.Line!.Rates, check.Total));
        var booking = (await LoadAsync(id))!;
        Assert.Equal((0.5m, 24m, 3m), (booking.PricePerHour, booking.PricePerDay, booking.Total));
        Assert.Equal((0.5m, PriceUnit.Hour), (booking.Values.Single().Price, booking.Values.Single().PriceUnit));

        // A change recomputes both prices: "Lending" replaces the day price.
        Assert.True((await ChangeAsync(AdminUser, id,
            Request(Jdoe, At(Monday, "13:00"), At(Monday, "16:00"), machine, material.Values[0].Id, type.Values[0].Id))).Succeeded);
        booking = (await LoadAsync(id))!;
        Assert.Equal((0.5m, 48m, 7.5m), (booking.PricePerHour, booking.PricePerDay, booking.Total));
        Assert.Equal([("Lending", 48m, PriceUnit.Day), ("Thread", 0.5m, PriceUnit.Hour)],
            booking.Values.OrderBy(v => v.ValueName).Select(v => (v.ValueName, v.Price, v.PriceUnit)));

        // Later changes of price and unit keep the snapshot.
        var resource = (await Resources.GetAsync(machine))!;
        (resource.Price, resource.PriceUnit) = (2m, PriceUnit.Hour);
        Assert.True((await Resources.SaveAsync(Admin, resource)).Succeeded);
        type.Values[0].PriceUnit = PriceUnit.Hour;
        Assert.True((await Scope.ServiceProvider.GetRequiredService<ResourceOptionService>().SaveAsync(Admin, type)).Succeeded);
        booking = (await LoadAsync(id))!;
        Assert.Equal((0.5m, 48m, 7.5m), (booking.PricePerHour, booking.PricePerDay, booking.Total));
        Assert.Contains(booking.Values, v => (v.ValueName, v.PriceUnit) == ("Lending", PriceUnit.Day));
    }

    [Fact]
    public async Task Attributes_are_checked_and_stored_and_outlive_their_definition()
    {
        await InitAsync();
        F.Bookings.Attributes = BookingAttributeRulesTests.Definitions();
        var laser = await CreateResourceAsync("Laser cutter");
        var request = Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);

        var missing = await Bookings.CreateAsync(P(Jdoe), request);
        var id = await BookAsync(Jdoe, request with
        {
            Attributes = new Dictionary<string, string?> { ["terms"] = "true", ["paid-via"] = "cost-center" },
        });
        F.Bookings.Attributes = [];
        var details = (await Bookings.GetAsync(P(Jdoe), id))!;

        Assert.Equal(
            [(BookingProblemCode.AttributeRequired, "Attribute:terms"), (BookingProblemCode.AttributeRequired, "Attribute:paid-via")],
            missing.Problems.Select(p => (p.Code, p.Field)));
        Assert.Equal([("I accept the terms of use", "true"), ("Paid via", "Cost center")],
            details.Booking.Attributes.Select(a => (a.Label, a.ValueLabel ?? a.Value)));
    }

    [Fact]
    public async Task Changed_attributes_are_added_updated_and_removed()
    {
        await InitAsync();
        F.Bookings.Attributes = BookingAttributeRulesTests.Definitions();
        var laser = await CreateResourceAsync("Laser cutter");
        var request = Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser) with
        {
            Attributes = new Dictionary<string, string?> { ["terms"] = "true", ["paid-via"] = "cost-center" },
        };
        var id = await BookAsync(Jdoe, request);

        var added = request with { Attributes = new Dictionary<string, string?> { ["terms"] = "true", ["paid-via"] = "print-account", ["project"] = "P1" } };
        Assert.True((await ChangeAsync(AdminUser, id, added)).Succeeded);
        Assert.Equal([("paid-via", "print-account"), ("project", "P1"), ("terms", "true")],
            (await LoadAsync(id))!.Attributes.Select(a => (a.Key, a.Value)).OrderBy(a => a.Key));
        var changes = (await F.EventsAsync()).Count(e => e.Type == EventTypes.Bookings.Changed);

        Assert.True((await ChangeAsync(AdminUser, id, added)).Succeeded);
        Assert.Equal(changes, (await F.EventsAsync()).Count(e => e.Type == EventTypes.Bookings.Changed));

        Assert.True((await ChangeAsync(AdminUser, id, request)).Succeeded);
        Assert.Equal([("paid-via", "cost-center"), ("terms", "true")],
            (await LoadAsync(id))!.Attributes.Select(a => (a.Key, a.Value)).OrderBy(a => a.Key));
    }

    [Fact]
    public async Task Change_of_a_missing_or_cancelled_booking_is_refused()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var request = Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        var id = await BookAsync(Jdoe, request);
        var changedAt = (await LoadAsync(id))!.ChangedAt;

        Assert.Equal(BookingProblemCode.BookingNotFound, Assert.Single((await Bookings.CheckChangeAsync(Admin, 999, request)).Problems).Code);
        Assert.True((await Bookings.CancelAsync(Admin, id)).Succeeded);
        Assert.Equal(BookingProblemCode.Cancelled, Assert.Single((await Bookings.CheckChangeAsync(Admin, id, request)).Problems).Code);
        Assert.Equal(BookingProblemCode.Cancelled, Assert.Single((await Bookings.ChangeAsync(Admin, id, changedAt, request)).Problems).Code);
    }

    [Fact]
    public async Task Created_event_names_user_resources_and_interval()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await BookAsync(Assistant, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser));

        var entry = (await F.EventsAsync()).Single(e => e.Category == EventCategory.Bookings);
        Assert.Equal((EventTypes.Bookings.Created, "assistant", SubjectTypes.Booking, id.ToString(), "Laser cutter"),
            (entry.Type, entry.ActorName, entry.SubjectType, entry.SubjectId, entry.SubjectName));
        Assert.Equal("jdoe", entry.Details[EventDetailKeys.UserName]);
        Assert.Equal("2027-01-04 13:00–14:00", entry.Details[EventDetailKeys.Interval]);
    }

    [Fact]
    public async Task Concurrent_requests_for_the_last_instance()
    {
        using var test = new ConcurrentBookingTest();
        await test.RunAsync();
    }

    [Fact]
    public async Task Booking_waits_for_another_writer_and_sees_its_booking()
    {
        using var test = new ConcurrentBookingTest();
        await test.RunWhileAnotherWriterHoldsTheLockAsync();
    }

    [Fact]
    public async Task Only_bookable_resources_are_listed()
    {
        await InitAsync();
        var laserRole = (await F.Roles(Scope).SaveAsync(Admin, null, "Laser", [])).Id!;
        await CreateResourceAsync("Prusa MK4");
        await CreateResourceAsync("Laser cutter", r =>
        {
            r.BookableByAll = false;
            r.Roles.Add(new ResourceRole { RoleId = laserRole, Kind = ResourceRoleKind.Access });
        });
        var max = await F.CreateUserAsync("max");

        var staffOnly = await F.CreateUserAsync("staff-only");
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, (await F.Roles(Scope).SaveAsync(Admin, null, "Desk", [Permissions.BookForOthers])).Id!,
            staffOnly.Id)).Succeeded);
        static List<string> Names(List<BookableResource> list) => list.Select(r => r.Name).ToList();

        Assert.Equal(["Prusa MK4"], Names(await Bookings.GetBookableResourcesAsync(P(Jdoe))));
        Assert.Equal(["Prusa MK4"], Names(await Bookings.GetBookableResourcesAsync(P(Assistant))));
        Assert.Equal(["Prusa MK4"], Names(await Bookings.GetBookableResourcesAsync(P(Assistant), Jdoe.Id)));
        Assert.Equal(["Laser cutter", "Prusa MK4"], Names(await Bookings.GetBookableResourcesAsync(Admin, Jdoe.Id)));
        Assert.Equal(["Prusa MK4"], Names(await Bookings.GetBookableResourcesAsync(P(staffOnly))));
        Assert.Empty(await Bookings.GetBookableResourcesAsync(P(Jdoe), Anna.Id));
        Assert.Empty(await Bookings.GetBookableResourcesAsync(P(max)));
        var laser = (await Resources.GetAllAsync()).Single(r => r.Name == "Laser cutter").Id;
        Assert.Null(await Bookings.GetFormResourceAsync(P(Jdoe), laser));
        Assert.NotNull(await Bookings.GetFormResourceAsync(P(Assistant), laser, Jdoe.Id, keepIfBooked: true));
    }

    [Fact]
    public async Task Form_values_follow_the_user_the_booking_is_for()
    {
        await InitAsync();
        var material = await CreateOptionAsync("Material",
            new ResourceOptionValue { Name = "PLA" },
            new ResourceOptionValue { Name = "Resin", UsableByAll = false, Roles = [new ResourceOptionValueRole { RoleId = MemberRole }] },
            new ResourceOptionValue { Name = "Carbon", UsableByAll = false, Roles = [new ResourceOptionValueRole { RoleId = StaffRole }] });
        var printer = await CreateResourceAsync("Prusa MK4", r => r.Options.Add(new ResourceOptionAssignment { OptionId = material.Id }));
        async Task<List<string>> ValuesAsync(System.Security.Claims.ClaimsPrincipal actor, string? forUser) =>
            (await Bookings.GetFormResourceAsync(actor, printer, forUser))!.Options.Single().Option!.Values.Select(v => v.Name).Order().ToList();

        Assert.Equal(["PLA", "Resin"], await ValuesAsync(P(Assistant), Jdoe.Id));
        Assert.Equal(["Carbon", "PLA"], await ValuesAsync(P(Assistant), null));
        Assert.Equal(["Carbon", "PLA", "Resin"], await ValuesAsync(Admin, Jdoe.Id));
    }

    [Fact]
    public async Task Change_after_a_change_by_someone_else_is_rejected()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        var opened = (await LoadAsync(id))!.ChangedAt;

        var first = await Bookings.ChangeAsync(Admin, id, opened, Request(Jdoe, At(Monday, "13:00"), At(Monday, "15:00"), laser));
        var second = await Bookings.ChangeAsync(P(Assistant), id, opened, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:30"), laser));

        Assert.True(first.Succeeded);
        Assert.Equal([BookingProblemCode.ChangedMeanwhile], Codes(second));
        Assert.Equal(At(Monday, "15:00"), (await LoadAsync(id))!.End);
    }

    [Fact]
    public async Task Foreign_booking_is_not_found_but_visible_to_staff_and_booking_user()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await BookAsync(Assistant, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser));

        Assert.Null(await Bookings.GetAsync(P(Anna), id));
        Assert.NotNull(await Bookings.GetAsync(P(Jdoe), id));
        Assert.NotNull(await Bookings.GetAsync(P(Assistant), id));
        Assert.NotNull(await Bookings.GetAsync(Admin, id));
        Assert.Equal([BookingProblemCode.BookingNotFound], Codes(await Bookings.CancelAsync(P(Anna), id)));
    }

    [Fact]
    public async Task Resource_deleted_with_its_bookings()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Prusa MK4");
        var laser = await CreateResourceAsync("Laser cutter");
        var other = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), printer);
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        var laserOnly = await BookAsync(Jdoe, At(Monday, "15:00"), At(Monday, "16:00"), laser);
        await BookAsync(Anna, At(Monday, "16:00"), At(Monday, "17:00"), laser);

        Assert.Equal(3, await Resources.CountBookingsAsync(laser));
        Assert.True((await Resources.DeleteAsync(Admin, laser)).Succeeded);

        Assert.Equal("Prusa MK4", (await LoadAsync(other))!.ResourceName);
        Assert.Null(await LoadAsync(laserOnly));
        Assert.Single(await CountBookingsAsync());
    }

    [Fact]
    public async Task Value_deleted_keeps_the_snapshot()
    {
        await InitAsync();
        var material = await CreateOptionAsync("Material",
            new ResourceOptionValue { Name = "PLA" }, new ResourceOptionValue { Name = "PETG", Price = 0.7m });
        var printer = await CreateResourceAsync("Prusa MK4", r => r.Options.Add(new ResourceOptionAssignment { OptionId = material.Id }));
        var petg = material.Values.Single(v => v.Name == "PETG");
        var id = await BookAsync(Jdoe, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), printer, petg.Id));

        material.Values.Remove(petg);
        Assert.True((await Scope.ServiceProvider.GetRequiredService<ResourceOptionService>().SaveAsync(Admin, material)).Succeeded);

        var value = (await LoadAsync(id))!.Values.Single();
        Assert.Equal(("PETG", 0.7m, (int?)null), (value.ValueName, value.Price, value.ValueId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Bookings_of_deleted_accounts(bool deleteOwnedData)
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var own = await BookAsync(Ben, Request(Ben, At(Monday, "13:00"), At(Monday, "14:00"), laser) with { Note = "PLA" });
        var madeByStaff = await BookAsync(Assistant, Request(Ben, At(Monday, "15:00"), At(Monday, "16:00"), laser));
        var madeForOther = await BookAsync(Assistant, Request(Anna, At(Monday, "16:00"), At(Monday, "17:00"), laser));
        var users = Scope.ServiceProvider.GetRequiredService<UserAdminService>();
        F.Time.SetLocal(At(Monday, "14:30"));

        Assert.True((await users.DeleteAsync(Admin, Ben.Id, deleteOwnedData)).Succeeded);
        Assert.True((await users.DeleteAsync(Admin, Assistant.Id, deleteOwnedData: false)).Succeeded);

        // Not started: deleted in both modes, so the resource is free again.
        Assert.Null(await LoadAsync(madeByStaff));
        if (deleteOwnedData)
        {
            Assert.Null(await LoadAsync(own));
        }
        else
        {
            Assert.Null((await LoadAsync(own))!.UserId);
            var details = (await Bookings.GetAsync(Admin, own))!;
            Assert.Null(details.User);
            Assert.Null((await LoadAsync(own))!.Note);
            await using var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
            Assert.False(await db.BookingChanges.AnyAsync(c => c.BookingId == own));
            Assert.True(await db.BookingChanges.AnyAsync(c => c.BookingId == madeForOther));
        }

        var kept = (await LoadAsync(madeForOther))!;
        Assert.Equal((Anna.Id, (string?)null), (kept.UserId, kept.BookedById));
    }

    [Fact]
    public async Task Cancelled_booking_frees_the_resource()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await BookAsync(Jdoe, At(Monday.AddDays(2), "13:00"), At(Monday.AddDays(2), "14:00"), laser);

        Assert.True((await Bookings.CancelAsync(P(Jdoe), id)).Succeeded);
        await BookAsync(Anna, At(Monday.AddDays(2), "13:00"), At(Monday.AddDays(2), "14:00"), laser);

        var booking = (await LoadAsync(id))!;
        Assert.True(booking.IsCancelled);
        Assert.Equal(Jdoe.Id, booking.CancelledById);
        Assert.Equal([BookingProblemCode.Cancelled], Codes(await Bookings.CancelAsync(Admin, id)));
        Assert.Empty(await Bookings.GetMineAsync(P(Jdoe), includeCancelled: false));
        Assert.Single(await Bookings.GetMineAsync(P(Jdoe), includeCancelled: true));
    }

    [Fact]
    public async Task Deadline_passed_and_self_cancellation_disabled()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("Prusa MK4", r => r.CancellationDeadlineMinutes = null);
        var wednesday = Monday.AddDays(2);
        var id = await BookAsync(Jdoe, At(wednesday, "13:00"), At(wednesday, "14:00"), laser);
        var noCancel = await BookAsync(Jdoe, At(wednesday, "14:00"), At(wednesday, "15:00"), printer);
        F.Time.SetLocal(At(Monday.AddDays(1), "14:00"));

        var late = await Bookings.CancelAsync(P(Jdoe), id);
        var disabled = await Bookings.CancelAsync(P(Jdoe), noCancel);

        Assert.Equal([new BookingProblem(BookingProblemCode.CancellationDeadlinePassed, From: At(Monday.AddDays(1), "13:00"))], late.Problems);
        Assert.Equal([BookingProblemCode.SelfCancellationDisabled], Codes(disabled));
        Assert.True((await Bookings.CancelAsync(P(Assistant), noCancel)).Succeeded);
    }

    [Fact]
    public async Task Log_cancellation()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await BookAsync(Jdoe, At(Monday.AddDays(2), "13:00"), At(Monday.AddDays(2), "14:00"), laser);

        Assert.True((await Bookings.CancelAsync(P(Jdoe), id)).Succeeded);

        var entry = (await F.EventsAsync()).Last();
        Assert.Equal((EventCategory.Bookings, EventTypes.Bookings.Cancelled, "jdoe", "Laser cutter"),
            (entry.Category, entry.Type, entry.ActorName, entry.SubjectName));
    }

    [Fact]
    public async Task Own_booking_cannot_be_changed()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);

        var result = await ChangeAsync(Jdoe, id, Request(Jdoe, At(Monday, "13:00"), At(Monday, "15:00"), laser));

        Assert.Equal([BookingProblemCode.OwnBookingCannotBeChanged], Codes(result));
        Assert.False((await Bookings.GetAsync(P(Jdoe), id))!.CanChange);
    }

    [Fact]
    public async Task Staff_without_book_resources_book_for_themselves()
    {
        await InitAsync();
        var roles = F.Roles(Scope);
        var role = (await roles.SaveAsync(Admin, null, "Desk", [Permissions.BookForOthers])).Id!;
        var desk = await F.CreateUserAsync("desk");
        Assert.True((await roles.AddMemberAsync(Admin, role, desk.Id)).Succeeded);
        var printer = await CreateResourceAsync("Prusa MK4");

        var result = await Bookings.CreateAsync(P(desk), Request(desk, At(Monday, "13:00"), At(Monday, "14:00"), printer));

        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
        Assert.Equal(["Prusa MK4"], (await Bookings.GetBookableResourcesAsync(P(desk))).Select(r => r.Name));
    }

    [Fact]
    public async Task Staff_changes_an_own_booking_and_price_is_recomputed()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Prusa MK4", r => r.Price = 1m);
        var id = await BookAsync(Assistant, Request(Assistant, At(Monday, "13:00"), At(Monday, "15:00"), printer));
        Assert.True((await Bookings.GetAsync(P(Assistant), id))!.CanChange);

        var result = await ChangeAsync(Assistant, id, Request(Assistant, At(Monday, "13:00"), At(Monday, "16:00"), printer));

        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
        var booking = (await LoadAsync(id))!;
        Assert.Equal((At(Monday, "16:00"), 3m, Assistant.Id, Assistant.Id), (booking.End, booking.Total, booking.ChangedById, booking.UserId));
    }

    [Fact]
    public async Task Staff_extends_a_running_booking_and_price_is_recomputed()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Prusa MK4", r => r.Price = 1m);
        var id = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "15:00"), printer);
        F.Time.SetLocal(At(Monday, "14:00"));

        var result = await ChangeAsync(Assistant, id, Request(Jdoe, At(Monday, "13:00"), At(Monday, "16:00"), printer));

        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
        var booking = (await LoadAsync(id))!;
        Assert.Equal((At(Monday, "16:00"), 3m, Assistant.Id, Jdoe.Id), (booking.End, booking.Total, booking.ChangedById, booking.BookedById));
        var entry = (await F.EventsAsync()).Last();
        Assert.Equal((EventTypes.Bookings.Changed, "Interval"), (entry.Type, entry.Details[EventDetailKeys.Fields]));
    }

    [Fact]
    public async Task Change_into_a_conflict()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        await BookAsync(Anna, At(Monday, "15:00"), At(Monday, "16:00"), laser);

        var result = await ChangeAsync(Assistant, id, Request(Jdoe, At(Monday, "14:00"), At(Monday, "15:30"), laser));
        var moved = await ChangeAsync(Assistant, id, Request(Jdoe, At(Monday, "13:30"), At(Monday, "14:30"), laser));

        Assert.Equal([new BookingProblem(BookingProblemCode.Conflict, "Laser cutter", Field: BookingFields.Interval,
            From: At(Monday, "15:00"), To: At(Monday, "16:00"))], result.Problems);
        Assert.True(moved.Succeeded, "The booking itself does not count as conflict.");
    }

    [Fact]
    public async Task My_bookings_upcoming_sorted()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.Instances = 3);
        var wednesday = await BookAsync(Jdoe, At(Monday.AddDays(2), "13:00"), At(Monday.AddDays(2), "14:00"), laser);
        var monday = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        var forJdoe = await BookAsync(Assistant, Request(Jdoe, At(Monday, "15:00"), At(Monday, "16:00"), laser));
        F.Time.SetLocal(At(Monday, "14:30"));

        Assert.Equal([forJdoe, wednesday], (await Bookings.GetMineAsync(P(Jdoe), false)).Select(b => b.Id));
        Assert.DoesNotContain(monday, (await Bookings.GetMineAsync(P(Jdoe), true)).Select(b => b.Id));
        Assert.Empty(await Bookings.GetMineAsync(P(Assistant), false));
    }

    [Fact]
    public async Task Visibility_follows_view_bookings_not_book_for_others()
    {
        await InitAsync();
        var roles = F.Roles(Scope);
        var desk = await F.CreateUserAsync("desk");
        var helper = await F.CreateUserAsync("helper");
        Assert.True((await roles.AddMemberAsync(Admin, (await roles.SaveAsync(Admin, null, "Desk", [Permissions.ViewBookings])).Id!, desk.Id)).Succeeded);
        Assert.True((await roles.AddMemberAsync(Admin, (await roles.SaveAsync(Admin, null, "Helper", [Permissions.BookForOthers])).Id!, helper.Id)).Succeeded);
        var laser = await CreateResourceAsync("Laser cutter", r => r.Instances = 2);
        var annas = await BookAsync(Anna, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        var madeByHelper = await BookAsync(helper, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser));

        Assert.Null(await Bookings.GetAsync(P(helper), annas));
        Assert.Equal([BookingProblemCode.BookingNotFound], Codes(await Bookings.CancelAsync(P(helper), annas)));
        Assert.Null(await Bookings.GetAsync(P(helper), madeByHelper));
        Assert.NotNull(await Bookings.GetAsync(P(desk), annas));
        Assert.False((await Bookings.GetAsync(P(desk), annas))!.CanCancel);
        Assert.Null(await Bookings.GetAllAsync(P(helper), new BookingFilter(), 0, 10));
    }

    [Fact]
    public async Task All_bookings_with_filters_and_paging()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.Instances = 3);
        var printer = await CreateResourceAsync("Prusa MK4");
        var monday = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        var tuesday = await BookAsync(Anna, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "14:00"), printer);
        var wednesday = await BookAsync(Ben, At(Monday.AddDays(2), "13:00"), At(Monday.AddDays(2), "14:00"), laser);
        Assert.True((await Bookings.CancelAsync(Admin, wednesday)).Succeeded);
        async Task<List<int>> IdsAsync(BookingFilter filter, int skip = 0, int take = 10) =>
            (await Bookings.GetAllAsync(P(Assistant), filter, skip, take))!.Items.Select(b => b.Id).ToList();

        Assert.Equal([monday, tuesday], await IdsAsync(new BookingFilter()));
        Assert.Equal([monday, tuesday, wednesday], await IdsAsync(new BookingFilter(IncludeCancelled: true)));
        Assert.Equal([monday], await IdsAsync(new BookingFilter(ResourceId: laser)));
        Assert.Equal([tuesday], await IdsAsync(new BookingFilter(Search: "BERG")));
        Assert.Equal([tuesday], await IdsAsync(new BookingFilter(From: Monday.AddDays(1), To: Monday.AddDays(1))));
        // A number also finds the booking with that ID.
        Assert.Equal([tuesday], await IdsAsync(new BookingFilter(Search: tuesday.ToString(CultureInfo.InvariantCulture))));
        Assert.Empty(await IdsAsync(new BookingFilter(Search: "999999")));
        // With two or more digits the user search still applies: the number also finds the bookings of users whose name contains it.
        var numbered = await F.CreateUserAsync($"user{tuesday:D3}");
        var thursday = await BookAsync(Assistant, Request(numbered, At(Monday.AddDays(3), "13:00"), At(Monday.AddDays(3), "14:00"), printer));
        Assert.Equal([tuesday, thursday], await IdsAsync(new BookingFilter(Search: $" {tuesday:D3} ")));
        var page = (await Bookings.GetAllAsync(P(Assistant), new BookingFilter(IncludeCancelled: true), 1, 1))!;
        Assert.Equal([tuesday], page.Items.Select(b => b.Id));
        Assert.Equal(4, page.Total);
        Assert.Equal("anna", page.Items.Single().User!.UserName);
    }

    [Fact]
    public async Task History_records_create_change_and_cancel()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("Prusa MK4");
        var id = await BookAsync(Assistant, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser) with { Note = "PLA\nRoom 2" });

        Assert.True((await ChangeAsync(Assistant, id, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser)
            with { Note = "PETG\nRoom 2" })).Succeeded);
        Assert.True((await ChangeAsync(AdminUser, id, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), printer)
            with { Note = "PETG\nRoom 2" })).Succeeded);
        Assert.True((await Bookings.CancelAsync(Admin, id)).Succeeded);

        var history = (await Bookings.GetAsync(Admin, id))!.History;
        Assert.Equal([BookingChangeKind.Cancelled, BookingChangeKind.Changed, BookingChangeKind.Changed, BookingChangeKind.Created],
            history.Select(h => h.Kind));
        Assert.Equal(["admin", "admin", "assistant", "assistant"], history.Select(h => h.Actor!.UserName));
        var note = Assert.Single(history[2].Fields);
        Assert.Equal(BookingFields.Note, note.Field);
        Assert.Equal(["PLA", "Room 2"], note.Before);
        Assert.Equal(["PETG", "Room 2"], note.After);
        var resources = Assert.Single(history[1].Fields);
        Assert.Equal(BookingFields.Resource, resources.Field);
        Assert.Equal(["Laser cutter"], resources.Before);
        Assert.Equal(["Prusa MK4"], resources.After);
        var entry = (await F.EventsAsync()).Last(e => e.Type == EventTypes.Bookings.Changed && e.ActorName == "assistant");
        Assert.Equal("Note", entry.Details[EventDetailKeys.Fields]);
    }

    [Fact]
    public async Task History_keeps_entries_of_a_deleted_actor()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await BookAsync(Assistant, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser));

        await using (var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            db.Users.Remove(await db.Users.SingleAsync(u => u.Id == Assistant.Id));
            await db.SaveChangesAsync();
        }

        var entry = Assert.Single((await Bookings.GetAsync(Admin, id))!.History);
        Assert.Equal((BookingChangeKind.Created, (BookingPerson?)null), (entry.Kind, entry.Actor));
    }

    [Fact]
    public async Task Free_starts_per_day_use_the_users_schedules_and_bookings()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r =>
        {
            r.BookableByAll = false;
            r.Roles.Add(new ResourceRole { RoleId = MemberRole, Kind = ResourceRoleKind.Access });
        });
        await BookAsync(Anna, At(Monday, "12:00"), At(Monday, "17:00"), laser);

        var days = await Bookings.GetFreeStartsAsync(P(Jdoe), [laser], 60, Monday, Monday.AddDays(6));

        Assert.Equal(7, days.Count);
        Assert.Equal([At(Monday, "17:00")], days[Monday]);
        Assert.Equal(11, days[Monday.AddDays(1)].Count);
        Assert.Empty(days[Monday.AddDays(5)]);
        Assert.Empty((await Bookings.GetFreeStartsAsync(P(Assistant), [laser], 60, Monday, Monday))[Monday]);
    }

    [Fact]
    public async Task Free_starts_and_resources_for_another_user_follow_that_users_access_and_schedules()
    {
        await InitAsync();
        var evening = new OpeningHoursSchedule { Name = "Evening" }.OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Friday, "19:00", "22:00");
        var eveningId = (await Scope.ServiceProvider.GetRequiredService<OpeningHoursService>().SaveAsync(Admin, evening)).Id!.Value;
        var laser = await CreateResourceAsync("Laser cutter", r =>
        {
            r.BookableByAll = false;
            r.Roles.Add(new ResourceRole { RoleId = MemberRole, Kind = ResourceRoleKind.Access });
            r.RoleSchedules.Add(new ResourceRoleSchedule { RoleId = MemberRole, ScheduleId = eveningId });
        });

        var forJdoe = (await Bookings.GetFreeStartsAsync(P(Assistant), [laser], 60, Monday, Monday, Jdoe.Id))[Monday];

        Assert.Contains(At(Monday, "19:00"), forJdoe);
        Assert.Empty((await Bookings.GetFreeStartsAsync(P(Assistant), [laser], 60, Monday, Monday))[Monday]);
        Assert.Empty((await Bookings.GetFreeStartsAsync(P(Jdoe), [laser], 60, Monday, Monday, Anna.Id))[Monday]);
        Assert.Equal([laser], (await Bookings.GetFreeResourcesAsync(P(Assistant), [laser], At(Monday, "19:00"), At(Monday, "20:00"), Jdoe.Id))
            .Select(r => r.Id));
        Assert.Empty(await Bookings.GetFreeResourcesAsync(P(Assistant), [laser], At(Monday, "19:00"), At(Monday, "20:00")));
    }

    private RoleService Roles => F.Roles(Scope);

    private async Task DeactivateAsync(ApplicationUser user)
    {
        using var scope = F.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var stored = (await users.FindByIdAsync(user.Id))!;
        stored.IsDeactivated = true;
        Assert.True((await users.UpdateAsync(stored)).Succeeded);
    }

    [Fact]
    public async Task Book_without_access_offers_free_starts_for_a_user_without_access()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r =>
        {
            r.BookableByAll = false;
            r.Roles.Add(new ResourceRole { RoleId = StaffRole, Kind = ResourceRoleKind.Access });
        });
        var withoutAccess = (await Roles.SaveAsync(Admin, null, "Desk", [Permissions.BookForOthers, Permissions.BookWithoutAccess])).Id!;
        Assert.True((await Roles.AddMemberAsync(Admin, withoutAccess, Ben.Id)).Succeeded);

        Assert.NotEmpty((await Bookings.GetFreeStartsAsync(P(Ben), [laser], 60, Monday, Monday, Jdoe.Id))[Monday]);
        Assert.Empty((await Bookings.GetFreeStartsAsync(P(Assistant), [laser], 60, Monday, Monday, Jdoe.Id))[Monday]);
    }

    [Fact]
    public async Task New_booking_for_a_deactivated_user_is_rejected()
    {
        await InitAsync();
        var printer = await CreateResourceAsync("Prusa MK4");
        await DeactivateAsync(Anna);

        var result = await Bookings.CreateAsync(P(Assistant), Request(Anna, At(Monday, "13:00"), At(Monday, "14:00"), printer));

        Assert.Contains(result.Problems, p => p.Code == BookingProblemCode.UserDeactivated);
    }

    [Fact]
    public async Task Users_to_book_for_are_found_only_with_book_for_others()
    {
        await InitAsync();
        await DeactivateAsync(Ben);

        Assert.Empty(await Bookings.SearchBookingUsersAsync(P(Assistant), "a"));
        Assert.Empty(await Bookings.SearchBookingUsersAsync(P(Assistant), "ben"));
        Assert.Empty(await Bookings.SearchBookingUsersAsync(P(Jdoe), "anna"));
        Assert.Equal(["anna"], (await Bookings.SearchBookingUsersAsync(P(Assistant), "anna")).Select(p => p.UserName));
        Assert.Equal(["anna"], (await Bookings.SearchBookingUsersAsync(Admin, "Berg")).Select(p => p.UserName));
    }

    [Fact]
    public async Task For_me_is_the_signed_in_user()
    {
        await InitAsync();

        Assert.Equal(Assistant.Id, (await Bookings.GetSelfAsync(P(Assistant)))?.Id);
    }

    [Theory]
    [InlineData(EndRule.WithinOpeningHours)]
    [InlineData(EndRule.EndMayExceed)]
    [InlineData(EndRule.EndInLaterOpening)]
    public async Task Offered_start_times_and_the_save_check_agree(EndRule rule)
    {
        await InitAsync();
        var evening = new OpeningHoursSchedule { Name = "Evening" }.OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Friday, "19:00", "22:00");
        var eveningId = (await Scope.ServiceProvider.GetRequiredService<OpeningHoursService>().SaveAsync(Admin, evening)).Id!.Value;
        var laser = await CreateResourceAsync("Laser cutter", r =>
        {
            r.EndRule = rule;
            r.RoleSchedules.Add(new ResourceRoleSchedule { RoleId = MemberRole, ScheduleId = eveningId });
        });
        await BookAsync(Anna, At(Monday, "13:00"), At(Monday, "14:00"), laser);

        var offered = (await Bookings.GetFreeStartsAsync(P(Jdoe), [laser], 120, Monday, Monday))[Monday];

        Assert.NotEmpty(offered);
        for (var start = Monday; start < Monday.AddDays(1); start = start.AddMinutes(30))
        {
            var check = await Bookings.CheckAsync(P(Jdoe), Request(Jdoe, start, start.AddMinutes(120), laser));
            Assert.True(offered.Contains(start) == check.Succeeded, $"{rule} {start:HH:mm}: offered {offered.Contains(start)}, check {check.Succeeded}");
        }
    }

    [Fact]
    public async Task Any_of_a_group_uses_only_candidates_with_access_and_agrees_with_the_check()
    {
        await InitAsync();
        var mk4 = await CreateResourceAsync("Prusa MK4");
        var xl = await CreateResourceAsync("Prusa XL");
        var bambu = await CreateResourceAsync("Bambu X1", r =>
        {
            r.BookableByAll = false;
            r.Roles.Add(new ResourceRole { RoleId = StaffRole, Kind = ResourceRoleKind.Access });
        });
        await BookAsync(Anna, At(Monday, "14:00"), At(Monday, "15:00"), mk4);
        await BookAsync(Anna, At(Monday, "15:00"), At(Monday, "16:00"), xl);

        var starts = (await Bookings.GetFreeStartsAsync(P(Jdoe), [mk4, xl, bambu], 60, Monday, Monday))[Monday];

        Assert.Contains(At(Monday, "14:00"), starts);
        Assert.Contains(At(Monday, "15:00"), starts);
        Assert.DoesNotContain(At(Monday, "14:30"), starts);
        foreach (var start in starts)
        {
            var free = await Bookings.GetFreeResourcesAsync(P(Jdoe), [mk4, xl, bambu], start, start.AddHours(1));
            Assert.NotEmpty(free);
            Assert.DoesNotContain(free, r => r.Id == bambu);
            foreach (var resource in free)
            {
                Assert.True((await Bookings.CheckAsync(P(Jdoe), Request(Jdoe, start, start.AddHours(1), resource.Id))).Succeeded);
            }
        }

        Assert.Equal(["Prusa XL"], (await Bookings.GetFreeResourcesAsync(P(Jdoe), [mk4, xl], At(Monday, "14:00"), At(Monday, "15:00"))).Select(r => r.Name));
    }

    [Fact]
    public async Task New_resources_default_to_one_day_cancellation_deadline()
    {
        await InitAsync();
        var id = await CreateResourceAsync("Laser cutter");
        Assert.Equal(1440, (await Resources.GetAsync(id))!.CancellationDeadlineMinutes);
    }

    private async Task<List<int>> CountBookingsAsync()
    {
        await using var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        return await db.Bookings.Select(b => b.Id).ToListAsync();
    }

    /// <summary>Two parallel requests, each with its own connection.</summary>
    private sealed class ConcurrentBookingTest() : BookingTestBase()
    {
        public async Task RunAsync()
        {
            await InitAsync();
            var laser = await CreateResourceAsync("Laser cutter");
            var results = await Task.WhenAll(new[] { Jdoe, Anna }.Select(user => Task.Run(async () =>
            {
                using var scope = F.Services.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<BookingService>();
                return await service.CreateAsync(P(user), Request(user, At(Monday, "13:00"), At(Monday, "14:00"), laser));
            })));

            Assert.Single(results, r => r.Succeeded);
            Assert.Equal([BookingProblemCode.Conflict], results.Single(r => !r.Succeeded).Problems.Select(p => p.Code));
        }

        /// <summary>
        /// Another writer holds the write lock with an uncommitted booking when the request starts. With a deferred transaction the
        /// request would read before that commit and book the same instance; with the write lock (<see cref="WriteLock"/>) it waits and sees the booking.
        /// </summary>
        public async Task RunWhileAnotherWriterHoldsTheLockAsync()
        {
            await InitAsync();
            var laser = await CreateResourceAsync("Laser cutter");
            var factory = F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
            await using var other = await factory.CreateDbContextAsync();
            await using var tx = await other.Database.BeginTransactionAsync();
            other.Bookings.Add(new Booking
            {
                UserId = Anna.Id, BookedById = Anna.Id, Start = At(Monday, "13:00"), End = At(Monday, "14:00"), Culture = "en",
                ResourceId = laser, ResourceName = "Laser cutter",
            });
            await other.SaveChangesAsync();

            var request = Task.Run(async () =>
            {
                using var scope = F.Services.CreateScope();
                return await scope.ServiceProvider.GetRequiredService<BookingService>()
                    .CreateAsync(P(Jdoe), Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser));
            });
            await Task.Delay(500);
            Assert.False(request.IsCompleted, "The request must wait for the write lock.");
            await tx.CommitAsync();

            Assert.Equal([BookingProblemCode.Conflict], (await request).Problems.Select(p => p.Code));
        }
    }
}
