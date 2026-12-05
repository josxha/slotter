using Slotter.Components.Layout;
using Slotter.Configuration;

namespace Slotter.Tests.Components;

public class AppPageTitleTests
{
    [Theory]
    [InlineData("Resources", "Slotter", "Resources | Slotter")]
    [InlineData("Home", "Lab booking", "Home | Lab booking")]
    [InlineData(null, "Slotter", "Slotter")]
    public void Title_names_page_and_instance(string? title, string name, string expected) =>
        Assert.Equal(expected, AppPageTitle.Format(title, name));

    [Fact]
    public void Instance_name_defaults_to_Slotter() => Assert.Equal("Slotter", new AppOptions().Name);
}
