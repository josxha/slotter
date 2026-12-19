using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Components.Pages.Bookings;

namespace Slotter.Tests.Components;

public class BookingSelectionTests
{
    private const int Printers = 7;
    private const int Mk4 = 1, Xl = 2, Laser = 3, Mini = 4;

    private static readonly BookableResource[] Bookable =
    [
        new(Mk4, "Prusa MK4", Printers, "3D printing", 30),
        new(Xl, "Prusa XL", Printers, "3D printing", 30),
        new(Laser, "Laser cutter", null, null, 30),
    ];

    private static Resource R(int id) => new() { Id = id, Name = $"R{id}", SlotMinutes = 30 };

    private static BookingSelection Loaded(ChipKey? key)
    {
        var selection = new BookingSelection(Bookable);
        selection.Select(key);
        foreach (var id in selection.Missing())
        {
            selection.Add(R(id));
        }

        return selection;
    }

    [Fact]
    public void Another_chip_replaces_the_selection()
    {
        var selection = Loaded(ChipKey.Resource(Mk4));

        selection.Select(ChipKey.Resource(Laser));
        Assert.Equal(ChipKey.Resource(Laser), selection.Selected);

        selection.Select(ChipKey.AnyOf(Printers));
        Assert.Equal(ChipKey.AnyOf(Printers), selection.Selected);
        Assert.Equal(Printers, selection.AnyGroup);
    }

    [Fact]
    public void Any_is_offered_only_for_groups_with_two_bookable_resources()
    {
        Assert.True(new BookingSelection(Bookable).OffersAny(Printers));
        Assert.False(new BookingSelection([Bookable[0], Bookable[2]]).OffersAny(Printers));
    }

    [Fact]
    public void Slot_candidates_are_the_resource_or_the_resources_of_any()
    {
        Assert.Equal([Laser], Loaded(ChipKey.Resource(Laser)).SlotCandidates().Select(r => r.Id));
        var any = Loaded(ChipKey.AnyOf(Printers));
        Assert.Equal([Mk4, Xl], any.SlotCandidates().Select(r => r.Id));
        Assert.Empty(any.Missing());
    }

    [Fact]
    public void First_free_resource_is_preselected_and_kept_while_free()
    {
        var selection = Loaded(ChipKey.AnyOf(Printers));
        Assert.Null(selection.Input());

        selection.SetChoices([R(Mk4), R(Xl)]);
        Assert.Equal(Mk4, selection.Chosen);

        selection.Choose(Xl);
        selection.SetChoices([R(Mk4), R(Xl)]);
        Assert.Equal(Xl, selection.Chosen);

        selection.SetChoices([R(Mk4)]);
        Assert.Equal(Mk4, selection.Chosen);
        Assert.Equal(Mk4, selection.Input()!.Resource.Id);
    }

    [Fact]
    public void Resource_that_is_not_free_cannot_be_chosen()
    {
        var selection = Loaded(ChipKey.AnyOf(Printers));
        selection.SetChoices([R(Mk4)]);

        selection.Choose(Xl);

        Assert.Equal(Mk4, selection.Chosen);
    }

    [Fact]
    public void No_free_resource_is_an_empty_choice()
    {
        var selection = Loaded(ChipKey.AnyOf(Printers));
        selection.SetChoices([]);

        Assert.True(selection.HasEmptyChoice);
        Assert.Null(selection.Input());
    }

    [Fact]
    public void Single_resource_is_the_booking_input()
    {
        var selection = Loaded(ChipKey.Resource(Laser));

        Assert.Equal(Laser, selection.Input()!.Resource.Id);
        Assert.False(selection.HasEmptyChoice);
    }

    [Fact]
    public void Deselecting_drops_option_values_and_the_choice()
    {
        var selection = Loaded(ChipKey.AnyOf(Printers));
        selection.SetChoices([R(Mk4)]);
        selection.Input()!.Values[5] = 9;

        selection.Select(null);
        Assert.Null(selection.Chosen);
        Assert.Null(selection.Choices);
        Assert.Empty(selection.SlotCandidates());

        selection.Select(ChipKey.Resource(Mk4));
        Assert.Equal([Mk4], selection.Missing());
    }

    private static ResourceOption Option(int id, string name, params ResourceOptionValue[] values)
    {
        foreach (var v in values)
        {
            v.OptionId = id;
        }

        return new ResourceOption { Id = id, Name = name, Values = [.. values] };
    }

    private static BookingSelection WithOptions(ChipKey key, Func<int, List<ResourceOptionAssignment>> options)
    {
        var selection = new BookingSelection(Bookable);
        selection.Select(key);
        foreach (var id in selection.Missing())
        {
            var resource = R(id);
            resource.Options = options(id);
            selection.Add(resource);
        }

        return selection;
    }

    [Fact]
    public void Any_leaves_out_a_resource_whose_required_option_has_only_values_with_booking_rules()
    {
        var loan = Option(5, "Loan", new ResourceOptionValue { Id = 51, Name = "Lending", SlotMinutes = 1440 });
        var selection = WithOptions(ChipKey.AnyOf(Printers), id =>
            id == Mk4 ? [new ResourceOptionAssignment { OptionId = 5, Option = loan, Required = true }] : []);

        Assert.Equal([Xl], selection.SlotCandidates().Select(r => r.Id));
        Assert.Empty(selection.StepOptions());
    }

    [Fact]
    public void Values_chosen_for_any_go_to_the_chosen_resource_and_not_to_a_later_selection()
    {
        var type = Option(6, "Booking type", new ResourceOptionValue { Id = 61, Name = "On site" }, new ResourceOptionValue { Id = 62, Name = "Lending", SlotMinutes = 1440 });
        var selection = WithOptions(ChipKey.AnyOf(Printers), _ => [new ResourceOptionAssignment { OptionId = 6, Option = type, Required = true }]);
        selection.StepValues()[6] = 61;

        selection.SetChoices([R(Mk4), R(Xl)]);
        Assert.Equal(61, selection.Input()!.Values[6]);
        selection.StepValues()[6] = 62;
        selection.ApplySharedValues();
        Assert.Equal(62, selection.Input()!.Values[6]);

        selection.Select(ChipKey.Resource(Mk4));
        Assert.Null(selection.Input()!.Values.GetValueOrDefault(6));
    }
}
