using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Tests.Web;
using Slotter.Users;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// User attributes from configuration (<c>Users:Attributes</c>) through <see cref="UserAdminService"/>, <see cref="UserProfileService"/>
/// and the registration form over HTTP. "an administrator" and "a user manager" are the arranging administrator.
/// </summary>
[Binding]
[Scope(Feature = "user-attributes")]
public sealed class UserAttributesSteps(SlotterDriver driver, ServiceSteps service) : IDisposable
{
    private readonly Dictionary<string, string> _settings = [];
    private readonly AccountClient _account = new(driver);
    private Exception? _startup;
    private UserResult? _result;
    private FormOutcome? _outcome;
    private readonly List<Dictionary<string, string>> _seen = [];
    private IReadOnlyList<OwnAttribute>? _own;
    private UserPage? _page;

    public void Dispose() => _account.Dispose();

    private void Define(string key, string label = "Student number", int index = 0, bool editable = false, bool required = false)
    {
        _settings[$"Users:Attributes:{index}:Key"] = key;
        _settings[$"Users:Attributes:{index}:Label"] = label;
        _settings[$"Users:Attributes:{index}:EditableByUser"] = editable ? "true" : "false";
        _settings[$"Users:Attributes:{index}:Required"] = required ? "true" : "false";
    }

    private void Start()
    {
        if (!driver.HasServerStarted)
        {
            foreach (var (key, value) in _settings)
            {
                driver.Configure(key, value);
            }
        }

        _ = driver.Server;
    }

    private async Task<UserResult> SetAsync(string userName, string key, string value)
    {
        Start();
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        }

        await using var db = await driver.DbAsync();
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.UserName == userName);
        var input = new UserInput { UserName = userName, Email = user.Email ?? "", FirstName = user.FirstName, LastName = user.LastName, Attributes = new() { [key] = value } };
        var admin = await driver.AdministratorAsync();
        return _result = await driver.WithAsync<UserAdminService, UserResult>(s => s.UpdateAsync(admin, user.Id, input));
    }

    private static async Task<Dictionary<string, string>> ValuesAsync(IServiceProvider services, string userId)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await UserAttributeStore.GetAsync(db, scope.ServiceProvider.GetRequiredService<UserAttributeCatalog>(), userId);
    }

    // --- Definitions ---

    [Given(@"^two definitions with key ""([\w-]+)""$")]
    public void TwoDefinitions(string key)
    {
        Define(key);
        Define(key, "Matriculation number", 1);
    }

    [When(@"^the application starts$")]
    public void Starts()
    {
        using var app = new SlotterWebFactory(_settings);
        _startup = Record.Exception(() => app.Services);
    }

    [Then(@"^the start fails with an error naming ""([\w-]+)""$")]
    public void StartFails(string key)
    {
        Assert.NotNull(_startup);
        Assert.Contains($"\"{key}\"", _startup.ToString());
    }

    [Given(@"^attribute ""([\w-]+)"" with label ""([^""]+)"" and German label ""([^""]+)""$")]
    public void Localized(string key, string label, string german)
    {
        Define(key, label, editable: true);
        _settings["Users:Attributes:0:Labels:de"] = german;
    }

    [Given(@"^the UI language is German$")]
    public void German() { }

    [When(@"^the user opens `/account/manage`$")]
    public void OpensManage() => Start();

    [Then(@"^the field is labeled ""([^""]+)""$")]
    public void Labeled(string label)
    {
        using var scope = driver.Server.Services.CreateScope();
        Assert.Equal(label, scope.ServiceProvider.GetRequiredService<UserAttributeCatalog>().Definitions.Single().LabelFor(CultureInfo.GetCultureInfo("de")));
    }

    [Given(@"^attribute ""([\w-]+)"" with maximum length (\d+)$")]
    public void MaxLength(string key, int length)
    {
        Define(key);
        _settings["Users:Attributes:0:MaxLength"] = length.ToString(CultureInfo.InvariantCulture);
    }

    [When(@"^a value with (\d+) characters is saved$")]
    public Task SavesLong(int length) => SetAsync("ben", "student-number", new string('1', length));

    [Then(@"^the save is rejected with an error at the field$")]
    public async Task RejectedAtField()
    {
        Assert.Contains(_result!.Issues, i => i.Code == UserIssueCodes.AttributeTooLong && i.Field == UserFields.Attribute("student-number"));
        Assert.Empty(await ValuesAsync(driver.Server.Services, driver.User("ben").Id));
    }

    private async Task HasValueAsync(string userName, string key, string value)
    {
        Define(key);
        Assert.True((await SetAsync(userName, key, value)).Succeeded);
    }

    [Given(@"^""(\w+)"" has value ""(\d+)"" for ""([\w-]+)""$")]
    public Task HasValueFor(string userName, string value, string key) => HasValueAsync(userName, key, value);

    [Given(@"^""(\w+)"" has ""([\w-]+)"" = ""(\d+)""$")]
    public Task HasKeyValue(string userName, string key, string value) => HasValueAsync(userName, key, value);

    [When(@"^the definition is removed and later added again$")]
    public async Task RemovedAndAdded()
    {
        var id = driver.User("ben").Id;
        await using (var without = new SlotterWebFactory(new Dictionary<string, string> { ["ConnectionStrings:DefaultConnection"] = driver.Server.ConnectionString }))
        {
            _seen.Add(await ValuesAsync(without.Services, id));
        }

        var settings = new Dictionary<string, string>(_settings) { ["ConnectionStrings:DefaultConnection"] = driver.Server.ConnectionString };
        await using var again = new SlotterWebFactory(settings);
        _seen.Add(await ValuesAsync(again.Services, id));
    }

    [Then(@"^the value is hidden while undefined and shown again afterwards$")]
    public void HiddenThenShown()
    {
        Assert.Empty(_seen[0]);
        Assert.Equal("12345", _seen[1]["student-number"]);
    }

    [When(@"^an administrator sets ""([\w-]+)"" of ""(\w+)"" to ""(\d+)""$")]
    public async Task AdminSets(string key, string userName, string value)
    {
        Define(key);
        await SetAsync(userName, key, value);
    }

    [Then(@"^""(\w+)"" has the value and an ""account changed"" event lists ""([\w:-]+)""$")]
    public async Task HasValueAndEvent(string userName, string field)
    {
        Assert.True(_result!.Succeeded);
        Assert.Equal("12345", (await ValuesAsync(driver.Server.Services, driver.User(userName).Id))["student-number"]);
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Type == EventTypes.Authentication.AccountChanged);
        Assert.Contains(field, entry.Details[EventDetailKeys.Fields]);
    }

    [Given(@"^attribute ""([\w-]+)"" is not editable by the user$")]
    public async Task NotEditable(string key)
    {
        Define(key);
        Assert.True((await SetAsync("ben", key, "12345")).Succeeded);
    }

    [When(@"^""(\w+)"" opens `/account/manage`$")]
    public async Task UserOpensManage(string userName)
    {
        Start();
        var user = (await driver.WithAsync<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>, ApplicationUser?>(u => u.FindByNameAsync(userName)))!;
        _own = await driver.WithAsync<UserProfileService, IReadOnlyList<OwnAttribute>>(s => s.GetOwnAttributesAsync(user));
    }

    [Then(@"^the student number is shown read-only$")]
    public void ShownReadOnly()
    {
        var own = Assert.Single(_own!);
        Assert.Equal(("12345", false), (own.Value, own.Editable));
    }

    // --- Registration ---

    private async Task RegisterAsync()
    {
        Start();
        await driver.AdministratorAsync();
        _outcome = await _account.PostAsync("/account/register", "register",
            new() { ["Input.Email"] = "anna@example.org", ["Input.Password"] = "Secret-123", ["Input.ConfirmPassword"] = "Secret-123" });
    }

    private async Task<bool> AnnaExistsAsync()
    {
        await using var db = await driver.DbAsync();
        return await db.Users.AnyAsync(u => u.Email == "anna@example.org");
    }

    [Given(@"^attribute ""([\w-]+)"" is required and editable by the user$")]
    public void RequiredEditable(string key) => Define(key, "Department", editable: true, required: true);

    [When(@"^a person registers without a department$")]
    public Task RegistersWithoutDepartment() => RegisterAsync();

    [Then(@"^registration is rejected with an error at the department field$")]
    public async Task RegistrationRejected()
    {
        Assert.Equal(HttpStatusCode.OK, _outcome!.Status);
        Assert.True(_outcome.Shows(SlotterDriver.TextIn("en", "User_Err_AttributeRequired")));
        Assert.Contains("Input.Values[0].Value", _outcome.Html);
        Assert.False(await AnnaExistsAsync());
    }

    [Given(@"^no attributes are defined$")]
    public void NoAttributes() { }

    [When(@"^a person registers with email and password$")]
    public async Task Registers()
    {
        await RegisterAsync();
        _seen.Add(new() { ["page"] = await _account.GetStringAsync("/account/register") });
    }

    [Then(@"^the account is created and no attribute inputs are shown$")]
    public async Task CreatedWithoutInputs()
    {
        Assert.Equal(HttpStatusCode.Redirect, _outcome!.Status);
        Assert.True(await AnnaExistsAsync());
        Assert.DoesNotContain("Input.Values", _seen.Single()["page"]);
    }

    // --- LDAP and search ---

    [Given(@"^LDAP maps ""([\w-]+)"" to directory attribute ""(\w+)""$")]
    public void LdapMaps(string key, string attribute)
    {
        Define(key, editable: true);
        _settings["Ldap:Enabled"] = "true";
        _settings["Ldap:Host"] = "ldap.example.org";
        _settings["Ldap:BaseDn"] = "dc=example,dc=org";
        _settings[$"Ldap:AttributeMapping:Attributes:{key}"] = attribute;
    }

    [When(@"^""(\w+)"" signs in with LDAP and the directory has ""(\w+)"" = ""(\d+)""$")]
    public async Task LdapSignIn(string uid, string attribute, string value)
    {
        Start();
        driver.Server.Ldap.Add(uid, "Directory-1", new Dictionary<string, string?> { ["sn"] = "Doe", ["mail"] = $"{uid}@example.org", [attribute] = value });
        await driver.AdministratorAsync();
        Assert.True((await _account.SignInAsync(uid, "Directory-1")).SignedIn);
    }

    [Then(@"^""(\w+)"" has ""([\w-]+)"" = ""(\d+)"" and the field is read-only in the user form and on the profile page$")]
    public async Task LdapValueReadOnly(string userName, string key, string value)
    {
        await driver.AddExistingUserAsync(userName);
        Assert.Equal(value, (await ValuesAsync(driver.Server.Services, driver.User(userName).Id))[key]);
        var result = await SetAsync(userName, key, "1");
        Assert.Contains(result.Issues, i => i.Code == UserIssueCodes.AttributeSourced);
        await UserOpensManage(userName);
        Assert.False(Assert.Single(_own!).Editable);
    }

    [When(@"^a user manager searches ""(\d+)""$")]
    public async Task Searches(string term)
    {
        await driver.CreateUserAsync("carl", [Permissions.BookResources], act: false);
        var admin = await driver.AdministratorAsync();
        _page = await driver.WithAsync<UserAdminService, UserPage>(s => s.ListAsync(admin, term, UserStatusFilter.All, 0));
    }

    [Then(@"^""(\w+)"" is listed$")]
    public void Listed(string userName) => Assert.Equal([userName], _page!.Items.Select(u => u.UserName));
}
