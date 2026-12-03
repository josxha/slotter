using System.Reflection;
using System.Xml.Linq;
using Slotter.Authorization;
using Slotter.EventLog;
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

    [Fact]
    public void Every_role_issue_code_has_a_message()
    {
        var keys = Keys("AppStrings.resx");
        var codes = typeof(RoleIssueCodes).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetValue(null)!);
        Assert.All(codes, code => Assert.Contains($"Role_Err_{code}", keys));
    }

    [Fact]
    public void Every_permission_has_name_and_description()
    {
        var keys = Keys("AppStrings.resx");
        Assert.All(Permissions.All, p =>
        {
            Assert.Contains($"Permission_{p}", keys);
            Assert.Contains($"Permission_{p}_Description", keys);
        });
    }

    private static IEnumerable<string> Constants(Type type) =>
        type.GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral).Select(f => (string)f.GetValue(null)!);

    [Fact]
    public void Every_event_type_has_a_template()
    {
        var keys = Keys("AppStrings.resx");
        var nested = typeof(EventTypes).GetNestedTypes();
        Assert.All(Enum.GetValues<EventCategory>(), c => Assert.Contains(nested, t => t.Name == c.ToString()));
        Assert.All(nested, t => Assert.All(Constants(t), type => Assert.Contains($"Event_{t.Name}_{type}", keys)));
    }

    [Fact]
    public void Every_event_category_level_detail_and_code_has_a_text()
    {
        var keys = Keys("AppStrings.resx");
        Assert.All(Enum.GetValues<EventCategory>(), c => Assert.Contains($"EventCategory_{c}", keys));
        Assert.All(Enum.GetValues<EventLevel>(), l => Assert.Contains($"EventLevel_{l}", keys));
        Assert.All(Constants(typeof(EventDetailKeys)), k => Assert.Contains($"EventDetail_{k}", keys));
        var codes = Constants(typeof(SignInMethods)).Concat(Constants(typeof(SignInFailureReasons)))
            .Concat(Enum.GetNames<Slotter.Data.LoginMethod>());
        Assert.All(codes, v => Assert.Contains($"EventValue_{v}", keys));
    }
}
