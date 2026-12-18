using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Resources;
using Slotter.Tests.Web;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Booking attributes from configuration (<c>Bookings:Attributes</c>) through <see cref="BookingService"/>. Bookings are for "Laser
/// cutter" Monday 13:00–14:00; the label "Paid via" belongs to "paid-via".
/// </summary>
[Binding]
[Scope(Feature = "booking-attributes")]
public sealed class BookingAttributesSteps(SlotterDriver driver)
{
    private readonly Dictionary<string, string> _attribute = [];
    private CultureInfo _culture = CultureInfo.GetCultureInfo("en");
    private Exception? _startup;
    private BookingResult? _result;
    private BookingDetails? _details;

    private void Define(string key, string type, bool required = false, string? label = null)
    {
        _attribute["Key"] = key;
        _attribute["Type"] = type;
        _attribute["Label"] = label ?? (key == "paid-via" ? "Paid via" : "I accept the terms of use");
        _attribute["Required"] = required ? "true" : "false";
    }

    private void Apply()
    {
        foreach (var (name, value) in _attribute)
        {
            driver.Configure($"Bookings:Attributes:0:{name}", value);
        }
    }

    private BookingAttributeDefinition Definition(string key)
    {
        if (!driver.HasServerStarted)
        {
            Apply();
        }

        using var scope = driver.Server.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<BookingService>().Attributes.Single(a => a.Key == key);
    }

    private async Task<BookingResult> BookAsync(string userName, IReadOnlyDictionary<string, string?> values)
    {
        if (!driver.HasServerStarted)
        {
            Apply();
        }

        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        }

        var resource = await driver.CreateResourceAsync("Laser cutter");
        var request = new BookingRequest(driver.User(userName).Id, driver.Day(0, 13), driver.Day(0, 14), [new BookingRequestItem(resource, [])],
            Attributes: values);
        return _result = await driver.WithAsync<BookingService, BookingResult>(s => s.CreateAsync(driver.Principal(userName), request));
    }

    private void ExpectRejectedAt(string key)
    {
        Assert.False(_result!.Succeeded, "The booking was saved.");
        Assert.Contains(_result.Problems, p => p.Field == BookingFields.Attribute(key));
    }

    private void SelectPaidVia()
    {
        Define("paid-via", "select", required: true);
        _attribute["Choices:0:Value"] = "Print account";
        _attribute["Choices:1:Value"] = "Cost center";
    }

    // --- Definitions ---

    [Given(@"^attribute ""([\w-]+)"" of type `select` without choices$")]
    public void SelectWithoutChoices(string key) => Define(key, "select");

    [When(@"^the application starts$")]
    public void Starts()
    {
        var settings = _attribute.ToDictionary(a => $"Bookings:Attributes:0:{a.Key}", a => a.Value);
        using var app = new SlotterWebFactory(settings);
        _startup = Record.Exception(() => app.Services);
    }

    [Then(@"^the start fails with an error naming ""([\w-]+)""$")]
    public void StartFails(string key)
    {
        Assert.NotNull(_startup);
        Assert.Contains($"\"{key}\"", _startup.ToString());
    }

    [Given(@"^attribute ""([\w-]+)"" with label ""([^""]+)"" and German label ""([^""]+)""$")]
    public void LocalizedLabel(string key, string label, string german)
    {
        Define(key, "checkbox", label: label);
        _attribute["Labels:de"] = german;
    }

    [Given(@"^the UI language is German$")]
    public void German() => _culture = CultureInfo.GetCultureInfo("de");

    [When(@"^the user opens `/book`$")]
    public void OpensBook() => Apply();

    [Then(@"^the checkbox is labeled ""([^""]+)""$")]
    public void Labeled(string label) => Assert.Equal(label, Definition("terms").LabelFor(_culture));

    [Given(@"^attribute ""([\w-]+)"" of type `checkbox`, required$")]
    public void RequiredCheckbox(string key) => Define(key, "checkbox", required: true);

    [When(@"^""(\w+)"" books without checking it$")]
    public Task BooksUnchecked(string userName) => BookAsync(userName, new Dictionary<string, string?> { ["terms"] = BookingAttributeRules.False });

    [Then(@"^the booking is rejected with a message at ""([\w-]+)""$")]
    public void RejectedAt(string key) => ExpectRejectedAt(key);

    [Given(@"^attribute ""paid-via"" of type `select`, required, with choices ""Print account"", ""Cost center""$")]
    public void RequiredSelect() => SelectPaidVia();

    [When(@"^""(\w+)"" books with ""([^""]+)""$")]
    public Task BooksWith(string userName, string value) => BookAsync(userName, new Dictionary<string, string?> { ["paid-via"] = value });

    [Then(@"^the booking is saved with ""([\w-]+)"" = ""([^""]+)""$")]
    public async Task SavedWith(string key, string value)
    {
        Assert.True(_result!.Succeeded, string.Join(", ", _result.Problems));
        var details = await driver.WithAsync<BookingService, BookingDetails?>(async s => await s.GetAsync(await driver.AdministratorAsync(), _result.Id!.Value));
        Assert.Equal(value, details!.Booking.Attributes.Single(a => a.Key == key).Value);
    }

    /// <summary>The scenario continues the requirement's example: "paid-via" is the required select with "Print account" and "Cost center".</summary>
    [When(@"^a booking is saved with ""paid-via"" = ""([^""]+)""$")]
    public Task SavedWithValue(string value)
    {
        SelectPaidVia();
        return BooksWith("jdoe", value);
    }

    [Given(@"^a booking with ""paid-via"" = ""([^""]+)""$")]
    public async Task BookingWith(string value)
    {
        SelectPaidVia();
        await BooksWith("jdoe", value);
        Assert.True(_result!.Succeeded, string.Join(", ", _result.Problems));
    }

    [When(@"^the definition ""([\w-]+)"" is removed and the application restarts$")]
    public async Task Restarts(string key)
    {
        var admin = await driver.AdministratorAsync();
        await using var restarted = new SlotterWebFactory(new Dictionary<string, string> { ["ConnectionStrings:DefaultConnection"] = driver.Server.ConnectionString });
        using var scope = restarted.Services.CreateScope();
        var bookings = scope.ServiceProvider.GetRequiredService<BookingService>();
        Assert.DoesNotContain(bookings.Attributes, a => a.Key == key);
        _details = await bookings.GetAsync(admin, _result!.Id!.Value);
    }

    [Then(@"^the booking details still show ""([^""]+): ([^""]+)""$")]
    public void StillShows(string label, string value)
    {
        var attribute = Assert.Single(_details!.Booking.Attributes);
        var localizer = driver.Server.Services.GetRequiredService<IStringLocalizer<AppStrings>>();
        Assert.Equal((label, value), (attribute.Label, BookingFormat.Attribute(attribute, localizer)));
    }

    [Given(@"^attribute ""([\w-]+)"" with link `([^`]+)`$")]
    public void WithLink(string key, string url)
    {
        Define(key, "checkbox");
        _attribute["Url"] = url;
    }

    [Then(@"^the label of the ""([\w-]+)"" checkbox links to `([^`]+)`$")]
    public void LinksTo(string key, string url) => Assert.Equal(url, Definition(key).Url);
}
