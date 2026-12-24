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

    [Theory]
    [InlineData("{RecipientName}")]
    [InlineData("/admin")]
    [InlineData("#top")]
    [InlineData("example.org")]
    public void Relative_and_placeholder_link_targets_are_removed(string href) =>
        Assert.Equal("<p>Click</p>", EmailHtml.Sanitize($"<p><a href=\"{href}\">Click</a></p>"));

    [Fact]
    public void A_value_never_becomes_a_link_target()
    {
        var template = new EmailTemplateContent("Hi", "<p><a href=\"{RecipientName}\">Profile</a></p>", "Open");

        var mail = EmailTemplateRenderer.Render(new EmailRecipient("a@example.org"), EmailTypes.BookingConfirmation, template,
            new Dictionary<string, string> { ["RecipientName"] = "javascript:alert(1)" }, "https://example.org/b");

        Assert.Contains("<p>Profile</p>", mail.HtmlBody);
        Assert.DoesNotContain("javascript", mail.HtmlBody);
    }

    [Fact]
    public void Product_name_and_logo_come_from_the_branding()
    {
        var template = new EmailTemplateContent("{ProductName}: hello", "<p>{Logo}</p><p>Welcome to {ProductName}</p>", "Open");
        var branding = new EmailBranding("Lab <booking>", "#7B1FA2", "https://example.org/branding/logo?v=abc");

        var mail = EmailTemplateRenderer.Render(new EmailRecipient("a@example.org"), EmailTypes.BookingConfirmation, template,
            new Dictionary<string, string>(), "https://example.org/b", branding);

        Assert.Equal("Lab <booking>: hello", mail.Subject);
        Assert.Contains("<img src=\"https://example.org/branding/logo?v=abc\" alt=\"Lab &lt;booking&gt;\"", mail.HtmlBody);
        Assert.Contains("Welcome to Lab &lt;booking&gt;", mail.HtmlBody);
        Assert.Contains("background:#7B1FA2;", mail.HtmlBody);
        Assert.StartsWith("Lab <booking>\n\nWelcome to Lab <booking>", mail.TextBody);
    }

    [Fact]
    public void Without_branding_the_Slotter_defaults_are_used()
    {
        var template = new EmailTemplateContent("{ProductName}", "<p>{Logo}</p>", "Open");

        var mail = EmailTemplateRenderer.Render(new EmailRecipient("a@example.org"), EmailTypes.BookingConfirmation, template,
            new Dictionary<string, string>(), "https://example.org/b");

        Assert.Equal("Slotter", mail.Subject);
        Assert.Contains("<img src=\"images/logo.png\"", mail.HtmlBody);
        Assert.Contains("background:#1C6DD0;", mail.HtmlBody);
    }

    [Fact]
    public void Logo_in_a_link_target_becomes_the_name()
    {
        var template = new EmailTemplateContent("Hi", "<p><a href=\"https://example.org/?from={Logo}\">Site {Logo}</a></p>", "Open");
        var branding = new EmailBranding("Lab booking", "#7B1FA2", "https://example.org/logo.png");

        var mail = EmailTemplateRenderer.Render(new EmailRecipient("a@example.org"), EmailTypes.BookingConfirmation, template,
            new Dictionary<string, string>(), "https://example.org/b", branding);

        Assert.Contains("<a href=\"https://example.org/?from=Lab%20booking\">Site <img src=\"https://example.org/logo.png\"", mail.HtmlBody);
        Assert.Contains("Site Lab booking (https://example.org/?from=Lab booking)", mail.TextBody);
    }

    [Fact]
    public void A_value_never_becomes_the_logo()
    {
        var template = new EmailTemplateContent("Hi", "<p>{RecipientName}</p>", "Open");

        var mail = EmailTemplateRenderer.Render(new EmailRecipient("a@example.org"), EmailTypes.BookingConfirmation, template,
            new Dictionary<string, string> { ["RecipientName"] = "{Logo}" }, "https://example.org/b");

        Assert.Contains("<p>{Logo}</p>", mail.HtmlBody);
        Assert.DoesNotContain("<img", mail.HtmlBody);
    }

    [Fact]
    public void Stored_bodies_are_sanitized_again_when_rendered()
    {
        var template = new EmailTemplateContent("Hi", "<p>Hello</p><script>alert(1)</script><a href=\"javascript:x()\">x</a>", "Open");

        var mail = EmailTemplateRenderer.Render(new EmailRecipient("a@example.org"), EmailTypes.BookingConfirmation, template,
            new Dictionary<string, string>(), "https://example.org/b");

        Assert.DoesNotContain("script", mail.HtmlBody);
        Assert.DoesNotContain("javascript", mail.HtmlBody);
    }

    [Fact]
    public void Values_in_the_subject_stay_on_one_line()
    {
        Assert.Equal("Booked: Laser cutter Total: 12.00",
            EmailHtml.FillSubject("Booked: {Details}", new Dictionary<string, string> { ["Details"] = "Laser cutter\nTotal: 12.00\n" }));
    }

    [Fact]
    public void Headings_of_every_level_are_kept() =>
        Assert.Equal("<h4>Title</h4><p>Text</p>", EmailHtml.Sanitize("<h4>Title</h4><p>Text</p>"));

    [Fact]
    public void Placeholders_in_a_plain_subject_are_not_decoded() =>
        Assert.Empty(EmailHtml.PlaceholdersIn("&#123;Code&#125;", html: false));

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
