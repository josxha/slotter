using System.Globalization;
using Microsoft.Extensions.Options;
using Slotter.Branding;

namespace Slotter.Configuration;

/// <summary>Validates the content language and branding keys of the "App" section on startup; each message names the offending key.</summary>
/// <remarks>Takes the service provider because configuration tests build services without a host environment.</remarks>
public sealed class AppOptionsValidator(IServiceProvider services) : IValidateOptions<AppOptions>
{
    public ValidateOptionsResult Validate(string? name, AppOptions options)
    {
        var errors = new List<string>();
        ValidateFile($"{AppOptions.SectionName}:{nameof(AppOptions.Logo)}", options.Logo, BrandingAssets.LogoTypes, errors);
        ValidateFile($"{AppOptions.SectionName}:{nameof(AppOptions.Favicon)}", options.Favicon, BrandingAssets.FaviconTypes, errors);

        if (!Localization.LocalizationExtensions.SupportedCultures.Contains(options.ContentLanguage))
        {
            errors.Add($"{AppOptions.SectionName}:{nameof(AppOptions.ContentLanguage)} must be one of {string.Join(", ", Localization.LocalizationExtensions.SupportedCultures)}: {options.ContentLanguage}");
        }

        var colorKey = $"{AppOptions.SectionName}:{nameof(AppOptions.PrimaryColor)}";
        if (options.PrimaryColor.Length > 0)
        {
            if (!BrandingColor.IsHex(options.PrimaryColor))
            {
                errors.Add($"{colorKey} must be a colour in the form #RRGGBB, e.g. #1C6DD0.");
            }
            else if (BrandingColor.ContrastToWhite(options.PrimaryColor) is var ratio && ratio < BrandingColor.MinimumContrast)
            {
                errors.Add(string.Create(CultureInfo.InvariantCulture,
                    $"{colorKey} {options.PrimaryColor} has a contrast of {ratio:0.0}:1 to white; at least {BrandingColor.MinimumContrast}:1 is needed. Choose a darker colour."));
            }
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }

    private void ValidateFile(string key, string path, IReadOnlyDictionary<string, string> types, List<string> errors)
    {
        if (path.Length == 0)
        {
            return;
        }

        if (BrandingAssets.ContentType(path, types) is null)
        {
            errors.Add($"{key} must be one of {string.Join(", ", types.Keys)}: {path}");
            return;
        }

        try
        {
            // Opened, not only checked for existence, so a file without read permission fails the start and not the first page.
            using var stream = File.OpenRead(ContentPaths.Resolve(services.GetService<IHostEnvironment>(), path));
            if (stream.Length > BrandingAssets.MaxFileSize)
            {
                errors.Add($"{key} is larger than 1 MB: {path}");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            errors.Add($"{key} cannot be read: {path}");
        }
    }
}
