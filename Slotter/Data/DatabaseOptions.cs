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

    /// <summary>
    /// PostgreSQL with the <see cref="WriteLock"/>. Used by the app and the tests. Collections are loaded in split queries: every resource
    /// query loads the group with its access roles and role schedules (auto-included), which in one joined query multiplies the rows.
    /// </summary>
    public static DbContextOptionsBuilder UseSlotterDatabase(this DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString, o => o.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)).AddInterceptors(WriteLock.Interceptor, Slotter.Wallets.WalletRefundInterceptor.Instance, Slotter.Payments.PaymentConfirmationInterceptor.Instance);

    /// <inheritdoc cref="UseSlotterDatabase(DbContextOptionsBuilder, string)"/>
    public static DbContextOptionsBuilder<TContext> UseSlotterDatabase<TContext>(this DbContextOptionsBuilder<TContext> options, string connectionString)
        where TContext : DbContext =>
        options.UseNpgsql(connectionString, o => o.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)).AddInterceptors(WriteLock.Interceptor, Slotter.Wallets.WalletRefundInterceptor.Instance, Slotter.Payments.PaymentConfirmationInterceptor.Instance);
}
