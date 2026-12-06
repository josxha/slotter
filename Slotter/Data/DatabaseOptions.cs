using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Slotter.Data;

public static class DatabaseOptions
{
    /// <summary>
    /// Identity schema of the database (without passkeys). Identity builds its part of the EF model from
    /// <c>IdentityOptions.Stores.SchemaVersion</c> of the application's service provider (Version1 if none is registered),
    /// so every service provider that creates contexts must set this value, tests included.
    /// </summary>
    public static readonly Version IdentitySchema = IdentitySchemaVersions.Version2;

    /// <summary>PostgreSQL with the <see cref="WriteLock"/>. Used by the app and the tests.</summary>
    public static DbContextOptionsBuilder UseSlotterDatabase(this DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString).AddInterceptors(WriteLock.Interceptor);

    /// <inheritdoc cref="UseSlotterDatabase(DbContextOptionsBuilder, string)"/>
    public static DbContextOptionsBuilder<TContext> UseSlotterDatabase<TContext>(this DbContextOptionsBuilder<TContext> options, string connectionString)
        where TContext : DbContext =>
        options.UseNpgsql(connectionString).AddInterceptors(WriteLock.Interceptor);
}
