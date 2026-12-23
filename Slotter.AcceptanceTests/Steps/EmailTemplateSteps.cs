using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Email;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Customized email templates, arranged through <see cref="EmailTemplateService"/> by the administrator. Shared by email-templates,
/// email-templates-ui and backups. Templates are named by their English name ("Booking confirmation"), languages as "English" or
/// "German".
/// </summary>
[Binding]
public sealed class EmailTemplateSteps(SlotterDriver driver)
{
    /// <summary>The last content saved per type and language.</summary>
    public Dictionary<(string Type, string Culture), EmailTemplateInput> Saved { get; } = [];

    /// <summary>The email type of an English name, e.g. "Booking confirmation".</summary>
    public static string TypeOf(string name) =>
        EmailPlaceholders.AllTypes.Single(t => SlotterDriver.TextIn("en", $"EmailType_{t}") == name);

    /// <summary>"en" or "de" for "English" or "German".</summary>
    public static string CultureOf(string language) => language switch
    {
        "English" => "en",
        "German" => "de",
        _ => throw new ArgumentOutOfRangeException(nameof(language), language, null),
    };

    /// <summary>The default template of <paramref name="type"/> in <paramref name="culture"/>.</summary>
    public Task<EmailTemplateContent> DefaultAsync(string type, string culture) =>
        driver.WithAsync<EmailTemplateService, EmailTemplateContent>(s => Task.FromResult(s.GetDefault(type, culture)));

    /// <summary>Saves the template as the administrator; parts left out keep the default. Returns the issues.</summary>
    public async Task<List<EmailTemplateIssue>> SaveAsync(string type, string culture, string? subject = null, string? body = null,
        string? action = null)
    {
        var defaults = await DefaultAsync(type, culture);
        var input = new EmailTemplateInput(subject ?? defaults.Subject, body ?? defaults.BodyHtml, action ?? defaults.ActionLabel);
        var admin = await driver.AdministratorAsync();
        var issues = await driver.WithAsync<EmailTemplateService, List<EmailTemplateIssue>>(s => s.SaveAsync(admin, type, culture, input));
        if (issues.Count == 0)
        {
            Saved[(type, culture)] = input;
        }

        return issues;
    }

    /// <summary>Saves the template and fails the step on issues.</summary>
    public async Task CustomizeAsync(string type, string culture, string? subject = null, string? body = null, string? action = null)
    {
        var issues = await SaveAsync(type, culture, subject, body, action);
        Assert.True(issues.Count == 0, string.Join(", ", issues));
    }

    [Given(@"^the (English|German) ""([^""]+)"" template is customized$")]
    public Task Customized(string language, string name) =>
        CustomizeAsync(TypeOf(name), CultureOf(language), subject: $"Customized {name}", body: null, action: "Customized action");

    [Given(@"^the (English|German) ""([^""]+)"" template is not customized$")]
    public async Task NotCustomized(string language, string name)
    {
        var (type, culture) = (TypeOf(name), CultureOf(language));
        var stored = await driver.WithAsync<EmailTemplateService, EmailTemplate?>(s => Task.FromResult(s.Find(type, culture)));
        Assert.Null(stored);
    }
}
