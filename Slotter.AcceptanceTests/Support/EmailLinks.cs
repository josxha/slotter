using System.Text.RegularExpressions;
using Slotter.Email;

namespace Slotter.AcceptanceTests.Support;

public static partial class EmailLinks
{
    /// <summary>The first link in the plain-text body of <paramref name="mail"/>.</summary>
    public static string Link(this EmailMessage mail) => LinkPattern().Match(mail.TextBody).Value;

    [GeneratedRegex(@"https?://\S+")]
    private static partial Regex LinkPattern();
}
