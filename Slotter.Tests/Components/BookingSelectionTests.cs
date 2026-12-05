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

    private static BookingSelection Loaded(params ChipKey[] keys)
    {
        var selection = new BookingSelection(Bookable);
        selection.Select(keys);
        foreach (var id in selection.Missing())
        {
            selection.Add(R(id));
        }

        return selection;
    }

    [Fact]
    public void Any_deselects_single_resources_of_its_group()
    {
        var selection = Loaded(ChipKey.Resource(Mk4), ChipKey.Resource(Laser));
        selection.Select([..selection.Selected, ChipKey.AnyOf(Printers)]);

        Assert.Equal([ChipKey.Resource(Laser), ChipKey.AnyOf(Printers)], selection.Selected);
    }

    [Fact]
    public void Single_resource_deselects_any_of_its_group()
    {
        var selection = Loaded(ChipKey.AnyOf(Printers), ChipKey.Resource(Laser));
        selection.Select([..selection.Selected, ChipKey.Resource(Xl)]);

        Assert.Equal([ChipKey.Resource(Laser), ChipKey.Resource(Xl)], selection.Selected);
    }

    [Fact]
    public void Any_is_offered_only_for_groups_with_two_bookable_resources()
    {
        Assert.True(new BookingSelection(Bookable).OffersAny(Printers));
        Assert.False(new BookingSelection([Bookable[0], Bookable[2]]).OffersAny(Printers));
    }

    [Fact]
    public void Slot_items_have_the_candidates_of_any_and_single_resources_alone()
    {
        var selection = Loaded(ChipKey.Resource(Laser), ChipKey.AnyOf(Printers));

        Assert.Equal([[Laser], [Mk4, Xl]], selection.SlotItems());
        Assert.Empty(selection.Missing());
    }

    [Fact]
    public void First_free_resource_is_preselected_and_kept_while_free()
    {
        var selection = Loaded(ChipKey.AnyOf(Printers));
        Assert.False(selection.AllChosen);

        selection.SetChoices(new() { [Printers] = [R(Mk4), R(Xl)] });
        Assert.Equal(Mk4, selection.Chosen[Printers]);

        selection.Choose(Printers, Xl);
        selection.SetChoices(new() { [Printers] = [R(Mk4), R(Xl)] });
        Assert.Equal(Xl, selection.Chosen[Printers]);

        selection.SetChoices(new() { [Printers] = [R(Mk4)] });
        Assert.Equal(Mk4, selection.Chosen[Printers]);
        Assert.True(selection.AllChosen);
    }

    [Fact]
    public void Resource_that_is_not_free_cannot_be_chosen()
    {
        var selection = Loaded(ChipKey.AnyOf(Printers));
        selection.SetChoices(new() { [Printers] = [R(Mk4)] });

        selection.Choose(Printers, Xl);

        Assert.Equal(Mk4, selection.Chosen[Printers]);
    }

    [Fact]
    public void No_free_resource_is_an_empty_choice()
    {
        var selection = Loaded(ChipKey.AnyOf(Printers));
        selection.SetChoices(new() { [Printers] = [] });

        Assert.True(selection.HasEmptyChoice);
        Assert.False(selection.AllChosen);
    }

    [Fact]
    public void Booking_items_are_single_resources_and_the_chosen_resource()
    {
        var selection = Loaded(ChipKey.Resource(Laser), ChipKey.AnyOf(Printers));
        selection.SetChoices(new() { [Printers] = [R(Xl)] });

        Assert.Equal([Laser, Xl], selection.RequestItems().Select(i => i.Resource.Id));
    }

    [Fact]
    public void Deselecting_drops_option_values_and_the_choice()
    {
        var selection = Loaded(ChipKey.Resource(Laser), ChipKey.AnyOf(Printers));
        selection.SetChoices(new() { [Printers] = [R(Mk4)] });
        selection.RequestItems()[0].Values[5] = 9;

        selection.Select([]);
        Assert.Empty(selection.Chosen);
        Assert.Empty(selection.Choices);

        selection.Select([ChipKey.Resource(Laser)]);
        Assert.Equal([Laser], selection.Missing());
    }

    [Fact]
    public void Unknown_resource_has_no_group()
    {
        var selection = Loaded(ChipKey.Resource(Mini), ChipKey.AnyOf(Printers));

        Assert.Equal([ChipKey.Resource(Mini), ChipKey.AnyOf(Printers)], selection.Selected);
    }
}
