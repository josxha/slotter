namespace Slotter.Email;

/// <summary>Transport security of the SMTP connection.</summary>
public enum SmtpSecurity
{
    /// <summary>Plain SMTP without encryption (development servers such as Mailpit).</summary>
    None,

    /// <summary>Plain connection upgraded with STARTTLS, usually port 587. Fails if the server does not offer it.</summary>
    StartTls,

    /// <summary>TLS from the first byte (implicit TLS, "SSL"), usually port 465.</summary>
    Ssl,
}

/// <summary>
/// SMTP settings, bound from the "Email" configuration section.
/// Nothing is sent unless <see cref="Enabled"/> is true.
/// </summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public bool Enabled { get; set; }

    public string Host { get; set; } = "";

    public int Port { get; set; } = 587;

    public SmtpSecurity Security { get; set; } = SmtpSecurity.StartTls;

    /// <summary>User name for SMTP authentication. Leave empty to send without authentication.</summary>
    public string UserName { get; set; } = "";

    public string Password { get; set; } = "";

    public string FromAddress { get; set; } = "";

    public string FromName { get; set; } = "Slotter";

    /// <summary>
    /// Public base URL of Slotter (e.g. <c>https://slotter.example.org/</c>). Every link in an email uses it,
    /// never the request's Host header. Required when <see cref="Enabled"/> is true.
    /// </summary>
    public string LinkBaseUrl { get; set; } = "";

    /// <summary>Upper limit for connecting, authenticating and sending one message.</summary>
    public int TimeoutSeconds { get; set; } = 30;
}
