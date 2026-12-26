using System.Reflection;
using System.Xml.Linq;
using Slotter.Authorization;
using Slotter.EventLog;
using Slotter.OpeningHours;
using Slotter.Users;

namespace Slotter.Tests;

public class ResourceTests
{
    private static string AppPath(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Slotter.slnx")))
        {
            dir = dir.Parent;
        }

        return Path.Combine([dir!.FullName, "Slotter", .. parts]);
    }

    private static string ResourcePath(string file) => AppPath("Resources", file);

    [Fact]
    public void Pages_use_the_app_page_title()
    {
        var direct = Directory.EnumerateFiles(AppPath("Components"), "*.razor", SearchOption.AllDirectories)
            .Where(f => Path.GetFileName(f) != "AppPageTitle.razor" && File.ReadAllText(f).Contains("<PageTitle>"))
            .Select(Path.GetFileName);
        Assert.Empty(direct);
    }

    [Theory]
    [InlineData("AppStrings.resx")]
    [InlineData("AppStrings.de.resx")]
    public void Ui_texts_do_not_name_the_product(string file)
    {
        // White labelling: the instance name (App:Name) replaces the product name; only the default logo's alt text names it.
        var named = XDocument.Load(ResourcePath(file)).Root!.Elements("data")
            .Where(e => (string)e.Attribute("name")! != "Layout_LogoAlt" && e.Element("value")!.Value.Contains("Slotter", StringComparison.Ordinal))
            .Select(e => (string)e.Attribute("name")!);
        Assert.Empty(named);
    }

    [Fact]
    public void Languages_are_named_in_their_own_language_in_every_ui_language()
    {
        string Value(string file, string key) => XDocument.Load(ResourcePath(file)).Root!.Elements("data")
            .Single(e => (string)e.Attribute("name")! == key).Element("value")!.Value;
        foreach (var culture in Slotter.Localization.LocalizationExtensions.SupportedCultures)
        {
            Assert.Equal(Value("AppStrings.resx", $"Language_{culture}"), Value("AppStrings.de.resx", $"Language_{culture}"));
        }

        Assert.Equal("Deutsch", Value("AppStrings.resx", "Language_de"));
        Assert.Equal("English", Value("AppStrings.resx", "Language_en"));
    }

    [Fact]
    public void Missing_option_message_names_the_option()
    {
        string Value(string file) => XDocument.Load(ResourcePath(file)).Root!.Elements("data")
            .Single(e => (string)e.Attribute("name")! == "Booking_Violation_OptionRequired").Element("value")!.Value;
        Assert.Equal("Select Material.", string.Format(Value("AppStrings.resx"), "Material"));
        Assert.Equal("Material auswählen.", string.Format(Value("AppStrings.de.resx"), "Material"));
    }

    [Fact]
    public void Every_permission_category_has_a_name()
    {
        var keys = Keys("AppStrings.resx");
        Assert.All(Permissions.Categories, c => Assert.Contains($"PermissionCategory_{c.Key}", keys));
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
    public void Every_user_issue_code_and_login_method_has_a_text()
    {
        var keys = Keys("AppStrings.resx");
        var codes = Constants(typeof(UserIssueCodes)).Where(c => c != UserIssueCodes.Identity);
        Assert.All(codes, code => Assert.Contains($"User_Err_{code}", keys));
        Assert.All(Enum.GetNames<Slotter.Data.LoginMethod>(), m => Assert.Contains($"User_LoginMethod_{m}", keys));
        Assert.All(Enum.GetNames<UserStatusFilter>(), s => Assert.Contains($"User_Status_{s}", keys));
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

    [Fact]
    public void Every_data_cleanup_section_and_problem_has_a_text()
    {
        var keys = Keys("AppStrings.resx");
        Assert.All(Enum.GetNames<Slotter.DataCleanup.DataCleanupSection>(), section =>
        {
            Assert.Contains($"DataCleanup_Section_{section}", keys);
            Assert.Contains($"DataCleanup_Section_{section}_Help", keys);
        });
        Assert.All(Enum.GetNames<Slotter.DataCleanup.DataCleanupProblem>(), p => Assert.Contains($"DataCleanup_Err_{p}", keys));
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
            .Concat(Constants(typeof(InvitationStates))).Concat(Constants(typeof(OwnedDataStates)))
            .Concat(Enum.GetNames<Slotter.Data.LoginMethod>())
            .Concat(Enum.GetNames<Slotter.DataCleanup.DataCleanupSection>()).Concat(Enum.GetNames<Slotter.DataCleanup.DataCleanupMode>());
        Assert.All(codes, v => Assert.Contains($"EventValue_{v}", keys));
    }
}
