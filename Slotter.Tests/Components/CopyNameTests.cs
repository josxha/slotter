using Slotter.Components;

namespace Slotter.Tests.Components;

public class CopyNameTests
{
    [Fact]
    public void Short_name_gets_the_suffix() => Assert.Equal("Laser (copy)", CopyName.Of("Laser", "{0} (copy)", 100));

    [Fact]
    public void Long_name_is_cut_so_the_suffix_fits()
    {
        var copy = CopyName.Of(new string('a', 98), "{0} (copy)", 100);

        Assert.Equal(100, copy.Length);
        Assert.EndsWith("a (copy)", copy);
    }
}
