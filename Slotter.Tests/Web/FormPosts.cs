using System.Net;
using System.Text.RegularExpressions;

namespace Slotter.Tests.Web;

/// <summary>Posts static server-rendered forms like a browser: antiforgery token from the form page, form name in <c>_handler</c>.</summary>
public static partial class FormPosts
{
    /// <summary>
    /// Loads <paramref name="formPage"/> (default <paramref name="action"/>) for the antiforgery token, then posts the fields.
    /// <paramref name="formName"/> null: no <c>_handler</c> field.
    /// </summary>
    public static async Task<HttpResponseMessage> PostFormAsync(this HttpClient client, string action, string? formName,
        Dictionary<string, string> fields, string? formPage = null)
    {
        var form = new Dictionary<string, string>(fields) { ["__RequestVerificationToken"] = await client.AntiforgeryTokenAsync(formPage ?? action) };
        if (formName is not null)
        {
            form["_handler"] = formName;
        }

        return await client.PostAsync(action, new FormUrlEncodedContent(form));
    }

    /// <summary>The antiforgery token of the first form on <paramref name="path"/>.</summary>
    public static async Task<string> AntiforgeryTokenAsync(this HttpClient client, string path)
    {
        var html = await client.GetStringAsync(path);
        return TokenPattern().Match(html) is { Success: true } m
            ? WebUtility.HtmlDecode(m.Groups[1].Value)
            : throw new InvalidOperationException($"No antiforgery token on {path}.");
    }

    [GeneratedRegex("<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex TokenPattern();
}
