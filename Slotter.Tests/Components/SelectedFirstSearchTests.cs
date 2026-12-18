using Slotter.Bookings;
using Slotter.Components.Shared;

namespace Slotter.Tests.Components;

public sealed class SelectedFirstSearchTests
{
    private static readonly BookingPerson Ben = new("1", "ben", "Ben Miller");
    private static readonly BookingPerson Anna = new("2", "anna", null);

    private static Task<IEnumerable<BookingPerson>> SearchAsync(BookingPerson? selected, string? term) =>
        SelectedFirstSearch.SearchAsync(selected, term, BookingPerson.Describe,
            (t, _) => Task.FromResult<List<BookingPerson>>(t == "ann" ? [Anna] : []), CancellationToken.None);

    [Fact]
    public async Task Text_of_the_selected_value_lists_the_selected_value() =>
        Assert.Equal([Ben], await SearchAsync(Ben, "Ben Miller (ben)"));

    [Fact]
    public async Task Other_text_searches() =>
        Assert.Equal([Anna], await SearchAsync(Ben, "ann"));

    [Fact]
    public async Task Without_selection_searches() =>
        Assert.Empty(await SearchAsync(null, "Ben Miller (ben)"));
}
