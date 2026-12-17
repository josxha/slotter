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
    private static readonly Lazy<IReadOnlyList<string>> EnglishOnly = new(() =>
    {
        var german = CultureInfo.GetCultureInfo("de");
        var english = Strings.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: false)!
            .Cast<DictionaryEntry>()
            .Select(e => (Key: (string)e.Key, English: e.Value as string, German: Strings.GetString((string)e.Key, german)))
            .ToList();
        // Words like "Details" or "Name" are English and German; skip strings that occur in a German text.
        var germanTexts = english.Select(e => e.German).OfType<string>().ToList();
        return english
            .Where(e => e.English is { Length: >= 3 } text && !text.Contains('{') && text.Any(char.IsLetter)
                        && !germanTexts.Any(g => ContainsWord(g, text)))
            .Select(e => e.English!)
            .Distinct()
            .ToList();
    });

    private static bool ContainsWord(string text, string words) =>
        Regex.IsMatch(text, $@"(?<!\p{{L}}){Regex.Escape(words)}(?!\p{{L}})");

    [Then(@"^all labels are German$")]
    public async Task AllLabelsGerman()
    {
        var page = await driver.PageAsync();
        await Microsoft.Playwright.Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("lang", new Regex("^de"));
        var text = await page.Locator("body").InnerTextAsync();
        var english = EnglishOnly.Value.Where(s => ContainsWord(text, s)).ToList();
        Assert.True(english.Count == 0, $"English texts on a German page: {string.Join(", ", english.Select(s => $"\"{s}\""))}");
    }
}
