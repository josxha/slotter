using System.Reflection;
using System.Xml.Linq;
using Slotter.OpeningHours;

namespace Slotter.Tests;

public class ResourceTests
{
    private static string ResourcePath(string file)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Slotter.slnx")))
        {
            dir = dir.Parent;
        }

        return Path.Combine(dir!.FullName, "Slotter", "Resources", file);
    }

    private static HashSet<string> Keys(string file) =>
        XDocument.Load(ResourcePath(file)).Root!.Elements("data").Select(e => (string)e.Attribute("name")!).ToHashSet();

    [Fact]
    public void English_and_German_have_the_same_keys()
    {
        var en = Keys("AppStrings.resx");
        var de = Keys("AppStrings.de.resx");
        Assert.Empty(en.Except(de));
        Assert.Empty(de.Except(en));
    }

    [Fact]
    public void Every_issue_code_has_a_message()
    {
        var keys = Keys("AppStrings.resx");
        var codes = typeof(ScheduleIssueCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Concat(typeof(DeleteIssueCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
            .Select(f => (string)f.GetValue(null)!);
        Assert.All(codes, code => Assert.Contains($"OH_Err_{code}", keys));
    }
}
