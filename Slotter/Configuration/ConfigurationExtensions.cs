using Microsoft.Extensions.Options;
using Slotter.Authentication;
using Slotter.EventLog;
using Slotter.OpeningHours;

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
            .ValidateOnStart();

        services.AddOptions<OpeningHoursOptions>()
            .Bind(configuration.GetSection(OpeningHoursOptions.SectionName))
            .Validate(o => TimeZoneInfo.TryFindSystemTimeZoneById(o.TimeZone, out _), "OpeningHours:TimeZone must be a known time zone id.")
            .ValidateOnStart();

        services.AddOptions<EventLogOptions>()
            .Bind(configuration.GetSection(EventLogOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services;
    }
}
