using Microsoft.Extensions.Options;
using Slotter.Localization;

namespace Slotter.Legal;

/// <summary>Validates the "Legal" section on startup; each message names the offending key.</summary>
/// <remarks>Takes the service provider because configuration tests build services without a host environment.</remarks>
public sealed class LegalOptionsValidator(IServiceProvider services) : IValidateOptions<LegalOptions>
{
    public ValidateOptionsResult Validate(string? name, LegalOptions options)
    {
        var errors = new List<string>();
        var notice = $"{LegalOptions.SectionName}:{nameof(LegalOptions.LegalNotice)}";
        if (options.LegalNotice.Url.Length > 0 && !IsHttpUrl(options.LegalNotice.Url))
        {
            errors.Add($"{notice}:Url must be an absolute http or https URL.");
        }

        ValidateDocument($"{LegalOptions.SectionName}:{nameof(LegalOptions.PrivacyPolicy)}", options.PrivacyPolicy, errors);
        ValidateDocument($"{LegalOptions.SectionName}:{nameof(LegalOptions.TermsOfUse)}", options.TermsOfUse, errors);
        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }

    private void ValidateDocument(string key, LegalDocumentOptions document, List<string> errors)
    {
        if (document.Url.Length > 0 && document.File.Length > 0)
        {
            errors.Add($"{key}: set either Url or File, not both.");
        }

        if (document.Url.Length > 0 && !IsHttpUrl(document.Url))
        {
            errors.Add($"{key}:Url must be an absolute http or https URL.");
        }

        if (document.Files.Count > 0 && document.File.Length == 0)
        {
            errors.Add($"{key}:Files needs {key}:File as the default for other languages.");
        }

        if (document.File.Length > 0 && !CanRead(document.File))
        {
            errors.Add($"{key}:File cannot be read: {document.File}");
        }

        foreach (var (culture, path) in document.Files)
        {
            if (!LocalizationExtensions.SupportedCultures.Contains(culture))
            {
                errors.Add($"{key}:Files:{culture} is not a supported UI language ({string.Join(", ", LocalizationExtensions.SupportedCultures)}).");
            }
            else if (!CanRead(path))
            {
                errors.Add($"{key}:Files:{culture} cannot be read: {path}");
            }
        }
    }

    private bool CanRead(string path) => System.IO.File.Exists(Configuration.ContentPaths.Resolve(services.GetService<IHostEnvironment>(), path));

    internal static bool IsHttpUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
