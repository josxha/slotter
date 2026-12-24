namespace Slotter.Email;

/// <summary>A customized email template for one email type and language. Without a row the default from resx applies.</summary>
public class EmailTemplate
{
    public const int SubjectMaxLength = 200;
    public const int BodyMaxLength = 20000;
    public const int ActionLabelMaxLength = 100;
    public const int TypeMaxLength = 64;
    public const int CultureMaxLength = 16;

    public int Id { get; set; }

    /// <summary>One of <see cref="EmailTypes"/>.</summary>
    public string Type { get; set; } = "";

    /// <summary>A supported UI culture, e.g. <c>en</c>.</summary>
    public string Culture { get; set; } = "";

    /// <summary>Plain text with placeholders.</summary>
    public string Subject { get; set; } = "";

    /// <summary>Sanitized HTML with placeholders (see <see cref="EmailHtml.Sanitize"/>).</summary>
    public string BodyHtml { get; set; } = "";

    public string ActionLabel { get; set; } = "";

    /// <summary>UTC.</summary>
    public DateTime UpdatedAt { get; set; }
}

/// <summary>Subject, body HTML and action label of a template, customized or default.</summary>
public sealed record EmailTemplateContent(string Subject, string BodyHtml, string ActionLabel, bool Customized = false);

/// <summary>Reads customized templates for rendering.</summary>
public interface IEmailTemplateSource
{
    /// <summary>The customized template of <paramref name="type"/> in <paramref name="culture"/>, or null for the default.</summary>
    EmailTemplate? Find(string type, string culture);
}
