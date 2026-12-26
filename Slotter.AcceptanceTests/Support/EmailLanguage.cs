using Slotter.Email;

namespace Slotter.AcceptanceTests.Support;

/// <summary>Checks the language of an email by the fixed text of its template: the subject, or the start of the body if the subject has none.</summary>
public static class EmailLanguage
{
    public static void Expect(EmailMessage mail, string language)
    {
        var culture = SlotterDriver.CultureOf(language);
        var other = culture == "en" ? "de" : "en";
        var subject = Prefix(culture, mail.Type, "Subject");
        if (subject.Length > 0 && subject != Prefix(other, mail.Type, "Subject"))
        {
            Assert.StartsWith(subject, mail.Subject);
            return;
        }

        var body = Prefix(culture, mail.Type, "Body");
        Assert.NotEqual(body, Prefix(other, mail.Type, "Body"));
        Assert.StartsWith(body, mail.TextBody);
    }

    /// <summary>Template text before the first placeholder.</summary>
    private static string Prefix(string culture, string type, string part)
    {
        var text = SlotterDriver.TextIn(culture, $"Email_{type}_{part}");
        var placeholder = text.IndexOf('{');
        return placeholder < 0 ? text : text[..placeholder];
    }
}
