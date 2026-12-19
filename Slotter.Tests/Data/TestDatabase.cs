using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Slotter.Data;
using Testcontainers.PostgreSql;

namespace Slotter.Tests.Data;

/// <summary>
/// One PostgreSQL server per test run: the server from environment variable <c>SLOTTER_TEST_POSTGRES</c> (connection string of a
/// user that may create databases), else a Testcontainers container (needs Docker). A template database is migrated once;
/// every <see cref="Create"/> clones it, so each test starts with an empty, migrated database.
/// </summary>
public sealed class TestDatabase : IDisposable
{
    public const string ServerVariable = "SLOTTER_TEST_POSTGRES";

    /// <summary>Per test process, so test runs sharing a server do not drop each other's template.</summary>
    private static readonly string Template = $"slotter_test_template_{Environment.ProcessId}";

    private static readonly Lazy<string> Server = new(StartServer, LazyThreadSafetyMode.ExecutionAndPublication);

    private readonly string _name;

    private TestDatabase(string name, string connectionString)
    {
        _name = name;
        ConnectionString = connectionString;
    }

    /// <summary>Connection string of this database.</summary>
    public string ConnectionString { get; }

    /// <summary>New database cloned from the migrated template; dropped on dispose.</summary>
    public static TestDatabase Create()
    {
        var server = Server.Value;
        var name = $"slotter_test_{Guid.NewGuid():N}";
        Execute(server, $"CREATE DATABASE \"{name}\" TEMPLATE \"{Template}\"");
        return new TestDatabase(name, With(server, name));
    }

    /// <summary>New empty database without schema; dropped on dispose.</summary>
    public static TestDatabase CreateEmpty()
    {
        var server = Server.Value;
        var name = $"slotter_test_{Guid.NewGuid():N}";
        Execute(server, $"CREATE DATABASE \"{name}\"");
        return new TestDatabase(name, With(server, name));
    }

    public void Dispose()
    {
        // FORCE ends this database's sessions; clearing only its pool keeps other tests' pooled connections.
        using (var connection = new NpgsqlConnection(ConnectionString)) NpgsqlConnection.ClearPool(connection);
        Execute(Server.Value, $"DROP DATABASE IF EXISTS \"{_name}\" WITH (FORCE)");
    }

    private static string StartServer()
    {
        var server = Environment.GetEnvironmentVariable(ServerVariable);
        if (string.IsNullOrWhiteSpace(server))
        {
            var container = new PostgreSqlBuilder("postgres:17-alpine").Build();
            container.StartAsync().GetAwaiter().GetResult();
            // Stopped by the Testcontainers resource reaper when the test process ends.
            server = container.GetConnectionString();
        }

        Execute(server, $"DROP DATABASE IF EXISTS \"{Template}\" WITH (FORCE)");
        Execute(server, $"CREATE DATABASE \"{Template}\"");
        using (var services = Services(With(server, Template)))
        using (var scope = services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Database.Migrate();
            db.EnsureInstanceSettingsAsync().GetAwaiter().GetResult();
        }

        // A template must have no open connections when it is cloned.
        using (var connection = new NpgsqlConnection(With(server, Template))) NpgsqlConnection.ClearPool(connection);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => DropTemplate(server);
        return server;
    }

    private static void DropTemplate(string server)
    {
        try
        {
            Execute(server, $"DROP DATABASE IF EXISTS \"{Template}\" WITH (FORCE)");
        }
        catch (Exception)
        {
            // Server already gone (container stopped); nothing to clean up.
        }
    }

    /// <summary>Services with a context on <paramref name="connectionString"/> and the app's Identity schema, as the app builds its model.</summary>
    public static ServiceProvider Services(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSlotterDatabase(connectionString));
        services.AddIdentityCore<ApplicationUser>(o => o.Stores.SchemaVersion = DatabaseOptions.IdentitySchema)
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        return services.BuildServiceProvider();
    }

    private static string With(string server, string database) =>
        new NpgsqlConnectionStringBuilder(server) { Database = database }.ConnectionString;

    private static void Execute(string server, string sql)
    {
        using var connection = new NpgsqlConnection(With(server, "postgres"));
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
