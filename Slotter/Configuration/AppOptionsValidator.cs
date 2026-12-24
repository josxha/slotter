using System.Globalization;
using Microsoft.Extensions.Options;
using Slotter.Branding;

namespace Slotter.Configuration;

/// <summary>Validates the branding keys of the "App" section on startup; each message names the offending key.</summary>
/// <remarks>Takes the service provider because configuration tests build services without a host environment.</remarks>
public sealed class AppOptionsValidator(IServiceProvider services) : IValidateOptions<AppOptions>
{
    public ValidateOptionsResult Validate(string? name, AppOptions options)
    {
        var errors = new List<string>();
        ValidateFile($"{AppOptions.SectionName}:{nameof(AppOptions.Logo)}", options.Logo, BrandingAssets.LogoTypes, errors);
        ValidateFile($"{AppOptions.SectionName}:{nameof(AppOptions.Favicon)}", options.Favicon, BrandingAssets.FaviconTypes, errors);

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

        var file = new FileInfo(Legal.LegalDocuments.Resolve(services.GetService<IHostEnvironment>(), path));
        if (BrandingAssets.ContentType(path, types) is null)
        {
            errors.Add($"{key} must be one of {string.Join(", ", types.Keys)}: {path}");
        }
        else if (!file.Exists)
        {
            errors.Add($"{key} cannot be read: {path}");
        }
        else if (file.Length > BrandingAssets.MaxFileSize)
        {
            errors.Add($"{key} is larger than 1 MB: {path}");
        }
    }
}
