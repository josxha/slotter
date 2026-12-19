using Slotter.Bookables;
using Slotter.Components.Pages.Bookables;

namespace Slotter.Tests.Components;

public class NewOptionRowsTests
{
    [Fact]
    public void Commit_adds_the_typed_value_once_and_clears_the_input()
    {
        var list = new List<NewResourceOption>();
        var rows = new NewOptionRows(list);
        rows.Add();
        var row = Assert.Single(list);
        rows.SetPending(row, " Wood ");
        rows.Commit(row);
        Assert.Equal("", rows.Pending(row));
        rows.SetPending(row, "wood");
        rows.Commit(row);
        rows.SetPending(row, null);
        rows.Commit(row);
        Assert.Equal(["Wood"], row.Values);
    }

    [Fact]
    public void CommitAll_keeps_text_typed_without_Enter_and_Remove_drops_the_row()
    {
        var list = new List<NewResourceOption>();
        var rows = new NewOptionRows(list);
        rows.Add();
        rows.Add();
        rows.SetPending(list[0], "Wood");
        rows.SetPending(list[1], "Red");
        rows.CommitAll();
        Assert.Equal([["Wood"], ["Red"]], list.Select(r => r.Values));

        var second = list[1];
        rows.Remove(0);
        Assert.Same(second, Assert.Single(rows.Rows));
    }
}
