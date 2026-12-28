using Slotter.Wiki;

namespace Slotter.Tests.Wiki;

public sealed class WikiRulesTests
{
    [Theory]
    [InlineData("Laser cutter: Safety rules", "laser-cutter-safety-rules")]
    [InlineData("  Übung für Drehbank  ", "uebung-fuer-drehbank")]
    [InlineData("Café crème", "cafe-creme")]
    [InlineData("!!!", "page")]
    [InlineData("New", "new-page")]
    [InlineData("Index", "index-page")]
    [InlineData("3D printing -- FAQ", "3d-printing-faq")]
    public void Address_from_title(string title, string expected) => Assert.Equal(expected, WikiRules.AddressFrom(title));

    [Fact]
    public void Address_from_a_long_title_is_cut_without_trailing_hyphen()
    {
        var address = WikiRules.AddressFrom(new string('a', 99) + " b");
        Assert.Equal(new string('a', 99), address);
        Assert.True(WikiRules.IsValidAddress(address));
    }

    [Theory]
    [InlineData("laser-cutter", true)]
    [InlineData("a", true)]
    [InlineData("3d-2", true)]
    [InlineData("Laser Cutter", false)]
    [InlineData("-laser", false)]
    [InlineData("laser-", false)]
    [InlineData("laser--cutter", false)]
    [InlineData("new", false)]
    [InlineData("index", false)]
    [InlineData("", false)]
    [InlineData("export.zip", false)]
    public void Valid_addresses(string address, bool valid) => Assert.Equal(valid, WikiRules.IsValidAddress(address));

    [Fact]
    public void Address_longer_than_100_characters_is_invalid() => Assert.False(WikiRules.IsValidAddress(new string('a', 101)));

    [Fact]
    public void Free_address_adds_the_first_free_number()
    {
        var taken = new HashSet<string> { "laser", "laser-2" };
        Assert.Equal("laser-3", WikiRules.FreeAddress("laser", taken.Contains));
        Assert.Equal("drill", WikiRules.FreeAddress("drill", taken.Contains));
        var longAddress = new string('a', 100);
        var free = WikiRules.FreeAddress(longAddress, a => a == longAddress);
        Assert.Equal(new string('a', 98) + "-2", free);
    }

    [Fact]
    public void Validation_trims_and_reports_problems()
    {
        var page = new WikiPage { Title = "  ", Content = new string('x', WikiPage.ContentMaxLength + 1), Audience = WikiAudience.Roles };
        var issues = WikiRules.NormalizeAndValidate(page);
        Assert.Equal([WikiIssueCode.TitleRequired, WikiIssueCode.ContentTooLong, WikiIssueCode.RolesRequired], issues.Select(i => i.Code));

        var tooLong = new WikiPage { Title = new string('t', 201) };
        Assert.Equal(WikiIssueCode.TitleTooLong, Assert.Single(WikiRules.NormalizeAndValidate(tooLong)).Code);
    }

    [Fact]
    public void Validation_drops_roles_unless_the_audience_is_roles()
    {
        var page = new WikiPage { Title = " Rules ", Audience = WikiAudience.Public, Roles = [new WikiPageRole { RoleId = "r" }] };
        Assert.Empty(WikiRules.NormalizeAndValidate(page));
        Assert.Equal(("Rules", "RULES"), (page.Title, page.NormalizedTitle));
        Assert.Empty(page.Roles);
    }

    [Fact]
    public void Cycle_detection()
    {
        var parents = new Dictionary<int, int?> { [1] = null, [2] = 1, [3] = 2 };
        Assert.True(WikiRules.CreatesCycle(1, 3, parents));
        Assert.True(WikiRules.CreatesCycle(1, 1, parents));
        Assert.False(WikiRules.CreatesCycle(3, 1, parents));
        Assert.False(WikiRules.CreatesCycle(2, null, parents));
    }

    [Fact]
    public void Readable_pages_follow_audience_and_parent()
    {
        var pages = new List<WikiPageAccess>
        {
            new(1, null, WikiAudience.Public, []),
            new(2, null, WikiAudience.Roles, ["staff"]),
            new(3, 2, WikiAudience.Public, []),
            new(4, 1, WikiAudience.SignedIn, []),
            new(5, null, WikiAudience.Roles, []),
        };

        Assert.Equal([1], WikiRules.Readable(pages, null, false).Order());
        Assert.Equal([1, 4], WikiRules.Readable(pages, new HashSet<string> { "member" }, false).Order());
        Assert.Equal([1, 2, 3, 4], WikiRules.Readable(pages, new HashSet<string> { "staff" }, false).Order());
        Assert.Equal([1, 2, 3, 4, 5], WikiRules.Readable(pages, null, true).Order());
    }

    [Fact]
    public void Readable_survives_a_stored_cycle()
    {
        var pages = new List<WikiPageAccess> { new(1, 2, WikiAudience.Public, []), new(2, 1, WikiAudience.Public, []) };
        Assert.Empty(WikiRules.Readable(pages, null, false));
    }

    [Fact]
    public void Preview_collapses_whitespace_and_keeps_short_text() => Assert.Equal("Wear goggles. Then start", WikiRules.Preview("  Wear goggles.\n\nThen   start "));

    [Fact]
    public void Preview_cuts_long_text_after_a_whole_word()
    {
        var preview = WikiRules.Preview(string.Join(' ', Enumerable.Repeat("goggles", 40)));
        Assert.EndsWith("goggles…", preview);
        Assert.True(preview.Length <= WikiRules.PreviewLength + 1);
        Assert.Equal(new string('x', WikiRules.PreviewLength) + "…", WikiRules.Preview(new string('x', 300)));
    }
}
