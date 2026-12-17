using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Resources;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>UI language checks against the app's resx strings.</summary>
[Binding]
public sealed class LocalizationSteps(SlotterDriver driver)
{
    private static readonly ResourceManager Strings = new("Slotter.Resources.AppStrings", typeof(AppStrings).Assembly);

    /// <summary>
    /// English UI strings that occur in no German UI string, without placeholders. A page in German must contain none of them
    /// as a whole word.
    /// </summary>
    /// <summary>
    /// English UI strings that occur in no German UI string, without placeholders. A page in German must contain none of them as a
    /// whole word. Keys missing in the German resx count as English: the app would show the English text.
    /// </summary>
    private static readonly Lazy<IReadOnlyList<string>> EnglishOnly = new(() =>
    {
        var english = Entries(CultureInfo.InvariantCulture);
        var german = Entries(CultureInfo.GetCultureInfo("de"));
        // Words like "Details" or "Name" are English and German; skip strings that occur in a German text.
        return english.Values
            .Where(text => text.Length >= 3 && !text.Contains('{') && text.Any(char.IsLetter)
                           && !german.Values.Any(g => ContainsWord(g, text)))
            .Distinct()
            .ToList();
    });

    /// <summary>The strings of one resx file, without fallback to the neutral culture.</summary>
    private static Dictionary<string, string> Entries(CultureInfo culture) =>
        Strings.GetResourceSet(culture, createIfNotExists: true, tryParents: false)!
            .Cast<DictionaryEntry>()
            .Where(e => e.Value is string)
            .ToDictionary(e => (string)e.Key, e => (string)e.Value!);

    private static bool ContainsWord(string text, string words) =>
        Regex.IsMatch(text, $@"(?<!\p{{L}}){Regex.Escape(words)}(?!\p{{L}})");

    [Then(@"^all labels are German$")]
    public async Task AllLabelsGerman()
    {
        await driver.ExpectNoAccessDeniedAsync();
        var page = await driver.PageAsync();
        await Microsoft.Playwright.Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("lang", new Regex("^de"));
        var text = await page.Locator("body").InnerTextAsync();
        var english = EnglishOnly.Value.Where(s => ContainsWord(text, s)).ToList();
        Assert.True(english.Count == 0, $"English texts on a German page: {string.Join(", ", english.Select(s => $"\"{s}\""))}");
    }
}
