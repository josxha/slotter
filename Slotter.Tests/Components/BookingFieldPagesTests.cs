using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.Tests.Web;

namespace Slotter.Tests.Components;

/// <summary>Prerendered pages with booking fields: resource and group forms, booking details with answers and the feedback form.</summary>
public sealed class BookingFieldPagesTests : IAsyncLifetime
{
    private readonly SlotterWebFactory _factory = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private static List<BookingField> Fields() =>
    [
        new() { Label = "Purpose", Type = BookingAttributeType.Text, Required = true, Phase = BookingFieldPhase.Booking },
        new() { Label = "Material", Type = BookingAttributeType.Select, Choices = ["PLA", "PETG"], Phase = BookingFieldPhase.Booking },
        new() { Label = "Returned with", Type = BookingAttributeType.Checklist, Choices = ["Battery", "Charger"], Phase = BookingFieldPhase.Feedback,
            FilledBy = BookingFieldFilledBy.Both },
    ];

    private static async Task<int> ScheduleAsync(ApplicationDbContext db)
    {
        var schedule = new Slotter.OpeningHours.OpeningHoursSchedule { Name = "Lab" };
        db.Add(schedule);
        await db.SaveChangesAsync();
        return schedule.Id;
    }

    [Fact]
    public async Task Resource_and_group_forms_list_their_fields()
    {
        int resource, group;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var g = new ResourceGroup { Name = "Cameras", BookingFields = Fields() };
            db.ResourceGroups.Add(g);
            var r = new Resource { Name = "Camera", DefaultScheduleId = await ScheduleAsync(db), BookingFields = Fields() };
            db.Resources.Add(r);
            await db.SaveChangesAsync();
            (resource, group) = (r.Id, g.Id);
        }

        using var admin = await _factory.SignedInClientAsync("admin", Permissions.ManageResources);

        foreach (var html in new[] { await admin.GetStringAsync($"/resources/{resource}"), await admin.GetStringAsync($"/resource-groups/{group}") })
        {
            Assert.Contains("data-testid=\"booking-fields\"", html);
            Assert.Equal(3, html.Split("data-testid=\"booking-field-label\"").Length - 1);
            Assert.Contains("data-testid=\"booking-field-filled-by\"", html);
            Assert.Contains("Battery", html);
            Assert.Contains("PETG", html);
        }
    }

    [Fact]
    public async Task Details_page_shows_answers_and_the_feedback_form_of_an_ended_booking()
    {
        // The first account becomes administrator.
        (await _factory.SignedInClientAsync("admin", Permissions.ManageResources)).Dispose();
        using var client = await _factory.SignedInClientAsync("jdoe", Permissions.BookResources);
        int id;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var user = await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByNameAsync("jdoe");
            var resource = new Resource { Name = "Camera", DefaultScheduleId = await ScheduleAsync(db), BookableByAll = true, BookingFields = Fields() };
            db.Resources.Add(resource);
            await db.SaveChangesAsync();
            var start = DateTime.Now.Date.AddDays(-2).AddHours(10);
            var booking = new Booking
            {
                UserId = user!.Id, BookedById = user.Id, Start = start, End = start.AddHours(1), CreatedAt = DateTime.UtcNow.AddDays(-3),
                ScheduledAt = DateTime.UtcNow.AddDays(-3),
                Items = [new BookingItem { ResourceId = resource.Id, ResourceName = "Camera" }],
                FieldValues =
                [
                    new BookingFieldValue
                    {
                        FieldId = resource.BookingFields[0].Id, Label = "Purpose", Type = BookingAttributeType.Text, Value = "Field trip",
                        Phase = BookingFieldPhase.Booking, FilledBy = BookingFieldFilledBy.User, GivenBy = BookingFieldGiver.User, GivenById = user.Id,
                    },
                ],
            };
            db.Bookings.Add(booking);
            await db.SaveChangesAsync();
            id = booking.Id;
        }

        var response = await client.GetAsync($"/bookings/{id}");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("data-testid=\"field-value\"", html);
        Assert.Contains("Field trip", html);
        Assert.Contains("data-testid=\"feedback-form\"", html);
        Assert.Contains("Charger", html);
        Assert.DoesNotContain("data-testid=\"complete\"", html);
    }
}
