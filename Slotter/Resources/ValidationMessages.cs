using System.Globalization;
using System.Resources;

namespace Slotter.Resources;

/// <summary>
/// Localized messages for data annotation attributes, e.g.
/// <c>[Required(ErrorMessageResourceType = typeof(ValidationMessages), ErrorMessageResourceName = nameof(ValidationMessages.Required))]</c>.
/// Values come from AppStrings.resx (keys prefixed with <c>Validation_</c>).
/// </summary>
public static class ValidationMessages
{
    private static readonly ResourceManager ResourceManager = new(typeof(AppStrings).FullName!, typeof(AppStrings).Assembly);

    public static string Required => Get("Validation_Required");
    public static string EmailAddress => Get("Validation_EmailAddress");
    public static string Phone => Get("Validation_Phone");
    public static string StringLengthRange => Get("Validation_StringLengthRange");
    public static string StringLengthMax => Get("Validation_StringLengthMax");
    public static string PasswordMismatch => Get("Validation_PasswordMismatch");

    private static string Get(string key) =>
        ResourceManager.GetString(key, CultureInfo.CurrentUICulture) ?? key;
}
