using System.Globalization;
using Slotter.Bookables;
using Slotter.Localization;

namespace Slotter.Tests.Localization;

/// <summary>Shown text, normalization and uniqueness of translations (content-translations).</summary>
public sealed class LocalizedTests
{
    private static Resource Laser() => new()
    {
        Name = "Laser cutter", Description = "CO2 laser", Translations = { ["de"] = new ContentTranslation("Lasercutter") },
    };

    [Fact]
    public void Translation_of_the_current_language_is_shown()
    {
        using var scope = CultureScope.Use(CultureInfo.GetCultureInfo("de"));

        Assert.Equal("Lasercutter", Laser().LocalName());
    }

    [Fact]
    public void Missing_translation_falls_back_to_the_content_language()
    {
        using var scope = CultureScope.Use(CultureInfo.GetCultureInfo("de"));

        Assert.Equal("CO2 laser", Laser().LocalDescription());
    }

    [Fact]
    public void Content_language_shows_the_stored_value()
    {
        using var scope = CultureScope.Use(CultureInfo.GetCultureInfo("en"));

        Assert.Equal("Laser cutter", Laser().LocalName());
    }

    [Fact]
    public void Normalize_trims_drops_empty_and_content_language_entries()
    {
        var (clean, problems) = TranslationRules.Normalize(new Dictionary<string, ContentTranslation>
        {
            ["de"] = new(" Lasercutter ", "  "),
            ["en"] = new("Laser"),
        }, "en", 100, 2000);

        Assert.Empty(problems);
        Assert.Equal(new ContentTranslation("Lasercutter", null), Assert.Single(clean).Value);
    }

    [Fact]
    public void Normalize_drops_a_translation_with_only_whitespace()
    {
        var (clean, _) = TranslationRules.Normalize(new Dictionary<string, ContentTranslation> { ["de"] = new(" ", null) }, "en", 100, 2000);

        Assert.Empty(clean);
    }

    [Fact]
    public void Normalize_reports_too_long_values_and_drops_unsupported_cultures()
    {
        var (clean, problems) = TranslationRules.Normalize(new Dictionary<string, ContentTranslation>
        {
            ["de"] = new(new string('x', 101), new string('y', 11)),
            ["fr"] = new("Découpeuse"),
        }, "en", 100, 10);

        Assert.Contains(new TranslationProblem("Name", "de", TranslationProblemKind.TooLong), problems);
        Assert.Contains(new TranslationProblem("Description", "de", TranslationProblemKind.TooLong), problems);
        Assert.Equal(2, problems.Count);
        Assert.False(clean.ContainsKey("fr"));
    }

    [Fact]
    public void Normalize_drops_descriptions_of_items_without_description()
    {
        var (clean, _) = TranslationRules.Normalize(new Dictionary<string, ContentTranslation> { ["de"] = new("PLA", "x") }, "en", 100, null);

        Assert.Null(clean["de"].Description);
    }

    [Fact]
    public void Duplicate_translation_in_German()
    {
        var other = new Resource { Name = "Laser cutter 2", Translations = { ["de"] = new ContentTranslation("lasercutter") } };

        Assert.Equal(["de"], TranslationRules.DuplicateNameCultures(other, [Laser()], "en"));
    }

    [Fact]
    public void Translation_equal_to_an_untranslated_name()
    {
        var plotter = new Resource { Name = "Plotter" };
        var cutting = new Resource { Name = "Cutting plotter", Translations = { ["de"] = new ContentTranslation("Plotter") } };

        Assert.Equal(["de"], TranslationRules.DuplicateNameCultures(cutting, [plotter], "en"));
    }

    [Fact]
    public void Different_names_in_every_language_are_unique()
    {
        var other = new Resource { Name = "Plotter", Translations = { ["de"] = new ContentTranslation("Schneideplotter") } };

        Assert.Empty(TranslationRules.DuplicateNameCultures(other, [Laser()], "en"));
    }

    [Fact]
    public void Missing_fields_list_values_without_translation()
    {
        var laser = Laser();

        Assert.Equal(["Description"], TranslationRules.MissingFields(laser.Name, laser.Description, laser.Translations, "de"));
        Assert.Empty(TranslationRules.MissingFields("Printers", null, new Dictionary<string, ContentTranslation> { ["de"] = new("Drucker") }, "de"));
    }

    [Fact]
    public void Copy_renames_each_translation_in_its_language()
    {
        var copy = Localized.CopyRenamed(Laser().Translations, n => string.Format(CultureInfo.CurrentUICulture.Name == "de" ? "{0} (Kopie)" : "{0} (copy)", n));

        Assert.Equal("Lasercutter (Kopie)", copy["de"].Name);
    }

    [Fact]
    public void Block_cause_of_an_event_names_the_event_in_the_ui_language()
    {
        var cause = new Slotter.BlockedTimes.BlockedTimeCause(new DateTime(2030, 1, 14), null, "Workshop",
            new Dictionary<string, ContentTranslation> { ["de"] = new("Werkstatt") });

        using (CultureScope.Use(System.Globalization.CultureInfo.GetCultureInfo("de")))
        {
            Assert.Equal("Werkstatt", cause.LocalReason);
        }

        Assert.Equal("Workshop", cause.LocalReason);
        Assert.Equal("Maintenance", new Slotter.BlockedTimes.BlockedTimeCause(new DateTime(2030, 1, 14), null, "Maintenance").LocalReason);
    }
}
