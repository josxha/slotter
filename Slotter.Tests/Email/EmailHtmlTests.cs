using Slotter.Email;

namespace Slotter.Tests.Email;

public sealed class EmailHtmlTests
{
    [Fact]
    public void Script_is_removed_and_formatting_kept()
    {
        var html = EmailHtml.Sanitize("<p><script>alert(1)</script><strong>Welcome</strong></p>");

        Assert.Equal("<p><strong>Welcome</strong></p>", html);
    }

    [Fact]
    public void Unsafe_link_target_keeps_the_text_only()
    {
        var html = EmailHtml.Sanitize("<p><a href=\"javascript:alert(1)\">Click</a></p>");

        Assert.Equal("<p>Click</p>", html);
    }

    [Fact]
    public void Attributes_styles_and_unsupported_tags_are_removed()
    {
        var html = EmailHtml.Sanitize("<p style=\"color:red\" class=\"x\"><span>Text</span><img src=\"x.png\"><a href=\"https://example.org\" onclick=\"x()\">Link</a></p>");

        Assert.Equal("<p>Text<a href=\"https://example.org\">Link</a></p>", html);
    }

    [Theory]
    [InlineData("mailto:info@example.org")]
    [InlineData("http://example.org/a")]
    public void Supported_link_targets_are_kept(string href) =>
        Assert.Contains($"href=\"{href}\"", EmailHtml.Sanitize($"<a href=\"{href}\">x</a>"));

    [Fact]
    public void Default_text_becomes_encoded_paragraphs()
    {
        Assert.Equal("<p>Hello {RecipientName},</p><p>a &amp; b<br>c</p>", EmailHtml.FromText("Hello {RecipientName},\n\na & b\nc"));
    }

    [Fact]
    public void Values_are_encoded_and_keep_line_breaks()
    {
        var html = EmailHtml.FillHtml("<p>{Details} {Unknown}</p>", new Dictionary<string, string> { ["Details"] = "<b>A</b>\nB" });

        Assert.Equal("<p>&lt;b&gt;A&lt;/b&gt;<br>B {Unknown}</p>", html);
    }

    [Fact]
    public void Plain_text_separates_blocks_lists_and_links()
    {
        var text = EmailHtml.ToText(
            "<h1>Title</h1><p>Read the <a href=\"https://example.org/rules\">house rules</a>.<br>Thanks</p>" +
            "<ul><li>One</li><li>Two</li></ul><ol><li>First</li><li>Second</li></ol><p><a href=\"https://example.org\">https://example.org</a></p>");

        Assert.Equal("Title\n\nRead the house rules (https://example.org/rules).\nThanks\n\n- One\n- Two\n\n1. First\n2. Second\n\nhttps://example.org", text);
    }

    [Fact]
    public void Placeholders_are_found_in_order_without_duplicates()
    {
        Assert.Equal(["RecipientName", "Code"], EmailHtml.PlaceholdersIn("<p>{RecipientName} {Code} {RecipientName} {not one}</p>"));
    }
}
