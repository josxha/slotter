using Slotter.Wiki;

namespace Slotter.Tests.Wiki;

public sealed class WikiHtmlTests
{
    [Fact]
    public void Script_is_removed_and_formatting_kept()
    {
        var html = WikiHtml.Sanitize("<p><script>alert(1)</script><strong>Wear goggles</strong></p>");
        Assert.Equal("<p><strong>Wear goggles</strong></p>", html);
    }

    [Fact]
    public void Image_and_styles_are_removed()
    {
        var html = WikiHtml.Sanitize("<p style=\"color:red\" class=\"x\">Text<img src=\"https://example.org/a.png\"></p>");
        Assert.Equal("<p>Text</p>", html);
    }

    [Theory]
    [InlineData("/wiki/laser-cutter", true)]
    [InlineData("https://example.org/a", true)]
    [InlineData("mailto:lab@example.org", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("//evil.example.org", false)]
    [InlineData("/\\evil.example.org", false)]
    [InlineData("wiki/relative", false)]
    [InlineData("", false)]
    public void Link_targets(string href, bool kept)
    {
        var html = WikiHtml.Sanitize($"<p><a href=\"{href}\">Click</a></p>");
        Assert.Equal(kept, html.Contains("<a ", StringComparison.Ordinal));
        Assert.Contains("Click", html);
    }

    [Fact]
    public void Tables_are_kept_with_spans_only_on_cells()
    {
        var html = WikiHtml.Sanitize("<table border=\"1\" colspan=\"2\"><tbody><tr><th colspan=\"2\">Step</th></tr><tr><td rowspan=\"1\">1</td><td>Check</td></tr></tbody></table>");
        Assert.Equal("<table><tbody><tr><th colspan=\"2\">Step</th></tr><tr><td rowspan=\"1\">1</td><td>Check</td></tr></tbody></table>", html);
    }

    [Fact]
    public void Link_attributes_besides_href_are_removed()
    {
        var html = WikiHtml.Sanitize("<a href=\"https://example.org\" target=\"_blank\" onclick=\"x()\">Site</a>");
        Assert.Equal("<a href=\"https://example.org\">Site</a>", html);
    }

    [Fact]
    public void Plain_text_has_no_markup_and_separates_blocks()
    {
        var text = WikiHtml.ToPlainText("<h2>Rules</h2><p>Be <strong>care</strong>ful</p><ul><li>One</li><li>Two</li></ul>");
        Assert.Equal("Rules Be careful One Two", text);
    }
}
