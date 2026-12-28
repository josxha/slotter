using Microsoft.Extensions.Options;
using System.ComponentModel.DataAnnotations;
using Slotter.Authentication;
using Slotter.Bookings;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.OpeningHours;
using Slotter.Users;

namespace Slotter.Configuration;

public static class ConfigurationExtensions
{
    /// <summary>Binds <see cref="AppSettings"/> and its sections, validating them on startup.</summary>
    public static IServiceCollection AddAppSettings(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AppSettings>()
            .Bind(configuration)
            .ValidateOnStart();

        services.AddOptions<LdapOptions>()
            .Bind(configuration.GetSection(LdapOptions.SectionName))
            .Validate(o => !o.Enabled || !string.IsNullOrWhiteSpace(o.Host), "Ldap:Host is required when Ldap:Enabled is true.")
            .Validate(o => !o.Enabled || !string.IsNullOrWhiteSpace(o.BaseDn), "Ldap:BaseDn is required when Ldap:Enabled is true.")
            .Validate(o => o.Port is > 0 and <= 65535, "Ldap:Port must be between 1 and 65535.")
            .Validate(o => !(o.UseSsl && o.StartTls), "Ldap:UseSsl and Ldap:StartTls cannot both be true.")
            .Validate<IOptions<UserAttributeOptions>>(
                (o, users) => UserAttributeRules.UnknownKeys(o.AttributeMapping.Attributes.Keys, users.Value.Attributes).Count == 0,
                "Ldap:AttributeMapping:Attributes may only map attributes defined in Users:Attributes.")
            .ValidateOnStart();

        services.AddOptions<OidcOptions>()
            .Bind(configuration.GetSection(OidcOptions.SectionName))
            .Validate(o => !o.Enabled || !string.IsNullOrWhiteSpace(o.Authority), "Oidc:Authority is required when Oidc:Enabled is true.")
            .Validate(o => !o.Enabled || !string.IsNullOrWhiteSpace(o.ClientId), "Oidc:ClientId is required when Oidc:Enabled is true.")
            .Validate(o => !o.Enabled || o.Authority.Length == 0 || IsHttpUrl(o.Authority), "Oidc:Authority must be an absolute http or https URL.")
            .Validate(o => !o.Enabled || o.EffectiveScopes.Contains("openid"), "Oidc:Scopes must contain openid.")
            .Validate(o => !o.Enabled || !string.IsNullOrWhiteSpace(o.ClaimMapping.UserName) || !string.IsNullOrWhiteSpace(o.ClaimMapping.Email),
                "Oidc:ClaimMapping:UserName or Oidc:ClaimMapping:Email is required when Oidc:Enabled is true.")
            .Validate<IOptions<UserAttributeOptions>>(
                (o, users) => UserAttributeRules.UnknownKeys(o.ClaimMapping.Attributes.Keys, users.Value.Attributes).Count == 0,
                "Oidc:ClaimMapping:Attributes may only map attributes defined in Users:Attributes.")
            .ValidateOnStart();
        services.AddOptions<UserAttributeOptions>()
            .Bind(configuration.GetSection(UserAttributeOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<UserAttributeOptions>, UserAttributeOptionsValidator>(); // names each invalid attribute

        services.AddOptions<BookingsOptions>()
            .Bind(configuration.GetSection(BookingsOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<BookingsOptions>, BookingsOptionsValidator>(); // names each invalid attribute

        services.AddOptions<OpeningHoursOptions>()
            .Bind(configuration.GetSection(OpeningHoursOptions.SectionName))
            .Validate(o => TimeZoneInfo.TryFindSystemTimeZoneById(o.TimeZone, out _), "OpeningHours:TimeZone must be a known time zone id.")
            .ValidateOnStart();

        services.AddOptions<AppOptions>()
            .Bind(configuration.GetSection(AppOptions.SectionName))
            .Validate(o => o.PublicUrl.Length == 0 || IsHttpUrl(o.PublicUrl), "App:PublicUrl must be an absolute http or https URL.")
            .Validate(o => CurrencyFormat.IsKnown(o.Currency), "App:Currency must be a known ISO 4217 currency code, e.g. EUR.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Name), "App:Name must not be empty.")
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<AppOptions>, AppOptionsValidator>(); // logo, tab icon and primary colour, naming each key
        services.AddSingleton<Slotter.Branding.BrandingAssets>();

        services.AddOptions<AccountOptions>()
            .Bind(configuration.GetSection(AccountOptions.SectionName))
            .Validate<IOptions<OidcOptions>, IOptions<LdapOptions>>(
                (o, oidc, ldap) => o.AllowLocalSignIn || oidc.Value.Enabled || ldap.Value.Enabled,
                "Accounts:AllowLocalSignIn can only be false when Oidc:Enabled or Ldap:Enabled is true; otherwise nobody can sign in.")
            .ValidateOnStart();

        services.AddOptions<Slotter.Calendar.CalendarFeedOptions>()
            .Bind(configuration.GetSection(Slotter.Calendar.CalendarFeedOptions.SectionName))
            .ValidateOnStart();

        services.AddOptions<Slotter.Payments.PaymentOptions>()
            .Bind(configuration.GetSection(Slotter.Payments.PaymentOptions.SectionName))
            .Validate(o => o.Deadline > TimeSpan.Zero, "Payments:Deadline must be a positive duration, e.g. 1.00:00:00 for 24 hours.")
            .ValidateOnStart();

        services.AddOptions<Slotter.Legal.LegalOptions>()
            .Bind(configuration.GetSection(Slotter.Legal.LegalOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<Slotter.Legal.LegalOptions>, Slotter.Legal.LegalOptionsValidator>(); // names each invalid key
        services.AddSingleton<Slotter.Legal.LegalDocuments>();

        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName))
            .Validate(o => !o.Enabled || !string.IsNullOrWhiteSpace(o.Host), "Email:Host is required when Email:Enabled is true.")
            .Validate(o => !o.Enabled || new EmailAddressAttribute().IsValid(o.FromAddress),
                "Email:FromAddress must be a valid address when Email:Enabled is true.")
            .Validate<IOptions<AppOptions>>((o, app) => !o.Enabled || IsHttpUrl(app.Value.PublicUrl),
                "App:PublicUrl is required when Email:Enabled is true (links in emails use it).")
            .Validate(o => Enum.IsDefined(o.Security), "Email:Security must be None, StartTls or Ssl.")
            .Validate(o => o.Port is > 0 and <= 65535, "Email:Port must be between 1 and 65535.")
            .Validate(o => o.TimeoutSeconds is >= 1 and <= 300, "Email:TimeoutSeconds must be between 1 and 300.")
            .ValidateOnStart();

        services.AddOptions<EventLogOptions>()
            .Bind(configuration.GetSection(EventLogOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<Slotter.Backups.BackupOptions>()
            .Bind(configuration.GetSection(Slotter.Backups.BackupOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services;
    }

    private static bool IsHttpUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
