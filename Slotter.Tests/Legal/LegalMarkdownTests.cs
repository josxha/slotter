using Slotter.Legal;

namespace Slotter.Tests.Legal;

public sealed class LegalMarkdownTests
{
    [Fact]
    public void Renders_headings_lists_emphasis_and_tables()
    {
        var html = LegalMarkdown.ToHtml("# Privacy\n\n- **one**\n- *two*\n\n| a | b |\n|---|---|\n| 1 | 2 |\n");
        Assert.Contains("<h1", html);
        Assert.Contains("<strong>one</strong>", html);
        Assert.Contains("<em>two</em>", html);
        Assert.Contains("<table>", html);
    }

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<img src=x onerror=alert(1)>")]
    public void Html_is_shown_as_text(string source)
    {
        var html = LegalMarkdown.ToHtml(source);
        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("<img", html);
        Assert.Contains("&lt;", html);
    }

    [Theory]
    [InlineData("[Contact](javascript:alert(1))")]
    [InlineData("[Contact](<java&#9;script:alert(1)>)")]
    [InlineData("[Contact](data:text/html,x)")]
    [InlineData("[Contact](JAVASCRIPT:alert(1))")]
    [InlineData("[Contact]()")]
    [InlineData("[Contact][x]\n\n[x]: vbscript:msgbox")]
    public void Unsafe_links_become_text(string source)
    {
        var html = LegalMarkdown.ToHtml(source);
        Assert.DoesNotContain("<a", html);
        Assert.Contains("Contact", html);
    }

    [Theory]
    [InlineData("[Contact](https://example.org)", "https://example.org")]
    [InlineData("[Contact](mailto:office@example.org)", "mailto:office@example.org")]
    [InlineData("[Contact](/terms-of-use)", "/terms-of-use")]
    [InlineData("[Contact](#section)", "#section")]
    public void Safe_links_stay(string source, string href)
    {
        Assert.Contains($"href=\"{href}\"", LegalMarkdown.ToHtml(source));
    }

    [Fact]
    public void Images_become_their_text()
    {
        var html = LegalMarkdown.ToHtml("![Logo](https://tracker.example.org/pixel.png)");
        Assert.DoesNotContain("<img", html);
        Assert.Contains("Logo", html);
    }

    [Fact]
    public void Bare_urls_link()
    {
        Assert.Contains("href=\"https://example.org\"", LegalMarkdown.ToHtml("See https://example.org"));
    }

    [Fact]
    public void Unsafe_angle_bracket_autolinks_become_text()
    {
        var html = LegalMarkdown.ToHtml("<javascript:alert(1)> and <https://example.org>");

        Assert.DoesNotContain("href=\"javascript", html);
        Assert.Contains("javascript:alert(1)", html);
        Assert.Contains("href=\"https://example.org\"", html);
    }

    [Fact]
    public void Unsafe_link_without_text_disappears()
    {
        var html = LegalMarkdown.ToHtml("Before [](javascript:alert(1)) after");

        Assert.DoesNotContain("<a", html);
        Assert.Contains("Before", html);
    }
}
