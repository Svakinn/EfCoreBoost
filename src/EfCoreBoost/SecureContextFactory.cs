// Copyright © 2026  Sveinn S. Erlendsson
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Azure.Core;
using Azure.Identity;
using EfCore.Boost.CFG;
using EfCore.Boost.Model;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using System.Data.Common;
// Optional but sometimes helps with tooling
using Microting.EntityFrameworkCore.MySql.Infrastructure;

namespace EfCore.Boost
{
    /// <summary>
    /// Static factory for creating <see cref="DbContext"/> instances with support for multiple database providers,
    /// Azure authentication (Managed Identity/Service Principal), and custom <see cref="IInterceptor"/> implementations.
    /// It handles connection string retrieval from configuration and provider-specific configurations.
    /// </summary>
    public static class SecureContextFactory
    {
        private static readonly MemoryCache AzureTokenCallbacks = new(new MemoryCacheOptions());
        private static readonly object AzureTokenCallbacksLock = new();

        /// <summary>
        /// Creates a <see cref="DbContext"/> instance using configuration settings.
        /// </summary>
        /// <typeparam name="T">The type of <see cref="DbContext"/> to create.</typeparam>
        /// <param name="configuration">The <see cref="IConfiguration"/> instance to retrieve connection settings from.</param>
        /// <param name="configName">The name of the connection configuration. If empty, uses the 'DefaultAppConnName' from configuration.</param>
        /// <param name="interceptors">An optional collection of <see cref="IInterceptor"/> to be applied to the <see cref="DbContext"/>.</param>
        /// <param name="migrationAssembly">The name of the assembly containing the migrations.</param>
        /// <param name="connection">Optional externally managed database connection used to create a non-owning DbContext instance.</param>
        /// <returns>A new instance of <typeparamref name="T"/>.</returns>
        /// <exception cref="Exception">Thrown if 'DefaultAppConnName' or the connection configuration is missing.</exception>
        public static T CreateDbContext<T>(IConfiguration configuration, string configName = "", IEnumerable<IInterceptor>? interceptors = null, string? migrationAssembly = null, DbConnection? connection = null) where T : DbContext
        {
            if (string.IsNullOrWhiteSpace(configName))
            {
                var dbConnName = configuration["DefaultAppConnName"];
                if (string.IsNullOrWhiteSpace(dbConnName))
                    throw new Exception("DefaultAppConnName missing or no value in config file !");
                configName = dbConnName;
            }
            var dbCfg = DbConnectionCfg.Get(configuration, configName);
            if (dbCfg == null || string.IsNullOrWhiteSpace(dbCfg.ConnectionString))
                throw new Exception("DbConfig for " + configName + " is missing !");
            var appliedInterceptors = ComposeInterceptors(interceptors, dbCfg.UseUtcSessionTimeZone);
            if (connection != null)
            {
                return CreateDbContext<T>(
                    connection,
                    dbCfg.UseAzure,
                    dbCfg.UseManagedIdentity,
                    dbCfg.AzureTenantId,
                    dbCfg.AzureClientId,
                    dbCfg.AzureClientSecret,
                    dbCfg.Provider,
                    appliedInterceptors,
                    migrationAssembly,
                    dbCfg.RetryCount ?? 5,
                    dbCfg.MaxRetryDelaySeconds ?? 30,
                    dbCfg.CommandTimeoutSeconds ?? 60,
                    dbCfg
                );
            }

            return CreateDbContext<T>(
                dbCfg.ConnectionString,
                dbCfg.UseAzure,
                dbCfg.UseManagedIdentity,
                dbCfg.AzureTenantId,
                dbCfg.AzureClientId,
                dbCfg.AzureClientSecret,
                dbCfg.Provider,
                appliedInterceptors,
                migrationAssembly,
                dbCfg.RetryCount ?? 5,
                dbCfg.MaxRetryDelaySeconds ?? 30,
                dbCfg.CommandTimeoutSeconds ?? 60,
                dbCfg
             );
        }

        public static DbConnection CreateConnection(IConfiguration configuration, string configName = "")
        {
            if (string.IsNullOrWhiteSpace(configName))
            {
                var dbConnName = configuration["DefaultAppConnName"];
                if (string.IsNullOrWhiteSpace(dbConnName))
                    throw new Exception("DefaultAppConnName missing or no value in config file !");
                configName = dbConnName;
            }

            var dbCfg = DbConnectionCfg.Get(configuration, configName);
            if (dbCfg == null || string.IsNullOrWhiteSpace(dbCfg.ConnectionString))
                throw new Exception("DbConfig for " + configName + " is missing !");

            return CreateConnection(
                dbCfg.ConnectionString,
                dbCfg.UseAzure,
                dbCfg.UseManagedIdentity,
                dbCfg.AzureTenantId,
                dbCfg.AzureClientId,
                dbCfg.AzureClientSecret,
                dbCfg.Provider);
        }

        public static DbConnection CreateConnection(
            string connectionString,
            bool useAzure = false,
            bool useManagedIdentity = false,
            string? tenantId = null,
            string? clientId = null,
            string? clientSecret = null,
            string? provider = null)
        {
            var prov = NormalizeProvider(provider);
            return prov switch
            {
                "sqlserver" => CreateSqlServerConnection(connectionString, useAzure, useManagedIdentity, tenantId, clientId, clientSecret),
                "postgresql" => new Npgsql.NpgsqlConnection(connectionString),
                "mysql" => new MySqlConnector.MySqlConnection(connectionString),
                _ => throw new Exception($"Unknown or unsupported provider: {prov}")
            };
        }

        private static SqlConnection CreateSqlServerConnection(
            string connectionString,
            bool useAzure,
            bool useManagedIdentity,
            string? tenantId,
            string? clientId,
            string? clientSecret)
        {
            var sqlBuilder = new SqlConnectionStringBuilder(connectionString);
            if (!useAzure)
                return new SqlConnection(sqlBuilder.ConnectionString);

            if (!useManagedIdentity && (string.IsNullOrEmpty(tenantId) || string.IsNullOrEmpty(clientId) || string.IsNullOrEmpty(clientSecret)))
                throw new ArgumentException("Azure authentication requires tenantId, clientId, and clientSecret when UseManagedIdentity is false.");

            // SqlClient uses the callback as part of the pool key. Reuse it only for the same configured identity.
            var key = (useManagedIdentity, useManagedIdentity ? null : tenantId, clientId, useManagedIdentity ? null : clientSecret);
            lock (AzureTokenCallbacksLock)
            {
                var callback = AzureTokenCallbacks.GetOrCreate<Func<SqlAuthenticationParameters, CancellationToken, Task<SqlAuthenticationToken>>>(key, entry =>
                {
                    entry.SlidingExpiration = TimeSpan.FromHours(1);
                    TokenCredential credential = useManagedIdentity
                        ? string.IsNullOrEmpty(clientId) ? new DefaultAzureCredential() : new ManagedIdentityCredential(clientId)
                        : new ClientSecretCredential(tenantId!, clientId!, clientSecret!);
                    return async (parameters, cancellationToken) =>
                    {
                        var resource = (parameters.Resource ?? "https://database.windows.net").TrimEnd('/');
                        var scope = resource.EndsWith("/.default", StringComparison.Ordinal) ? resource : resource + "/.default";
                        var token = await credential.GetTokenAsync(new TokenRequestContext([scope]), cancellationToken).ConfigureAwait(false);
                        return new SqlAuthenticationToken(token.Token, token.ExpiresOn);
                    };
                });
                return new SqlConnection(sqlBuilder.ConnectionString) { AccessTokenCallback = callback };
            }
        }

        public static T CreateDbContext<T>(
            DbConnection connection,
            bool useAzure = false,
            bool useManagedIdentity = false,
            string? tenantId = null,
            string? clientId = null,
            string? clientSecret = null,
            string? provider = null,
            IEnumerable<IInterceptor>? interceptors = null,
            string? migrationAssembly = null,
            int retryCount = 5,
            int maxRetryDelaySeconds = 30,
            int? commandTimeoutSeconds = 60,
            DbConnectionInfo? dbCfg = null
        )
        where T : DbContext
            => CreateContextWithConnection<T>(connection, useAzure, provider, interceptors, migrationAssembly,
                retryCount, maxRetryDelaySeconds, commandTimeoutSeconds, dbCfg, ownsSqlConnection: false);

        private static T CreateContextWithConnection<T>(DbConnection connection, bool useAzure, string? provider,
            IEnumerable<IInterceptor>? interceptors, string? migrationAssembly, int retryCount, int maxRetryDelaySeconds,
            int? commandTimeoutSeconds, DbConnectionInfo? dbCfg, bool ownsSqlConnection) where T : DbContext
        {
            var prov = NormalizeProvider(provider);
            var optionsBuilder = new DbContextOptionsBuilder<T>();
            switch (prov)
            {
                case "sqlserver":
                    optionsBuilder.UseSqlServer(connection, contextOwnsConnection: ownsSqlConnection, sql =>
                    {
                        if (commandTimeoutSeconds is { } to) sql.CommandTimeout(to);
                        if (!string.IsNullOrWhiteSpace(migrationAssembly))
                            sql.MigrationsAssembly(migrationAssembly);
                        if (dbCfg?.MaxBatchSize is { } mbs) sql.MaxBatchSize(mbs);
                        if (dbCfg?.SqlServerCompatibilityLevel is { } cl) sql.UseCompatibilityLevel(cl);
                        var shouldEnableRetries = (dbCfg?.RetryEnabled ?? useAzure) && retryCount > 0;
                        if (shouldEnableRetries)
                        {
                            sql.EnableRetryOnFailure(
                                maxRetryCount: retryCount,
                                maxRetryDelay: TimeSpan.FromSeconds(maxRetryDelaySeconds),
                                errorNumbersToAdd: null
                            );
                        }
                    });
                    break;
                case "postgresql":
                    optionsBuilder.UseNpgsql(connection, contextOwnsConnection: false, npgsql =>
                    {
                        if (!string.IsNullOrWhiteSpace(migrationAssembly))
                            npgsql.MigrationsAssembly(migrationAssembly);
                        if (commandTimeoutSeconds is { } to) npgsql.CommandTimeout(to);
                        if (dbCfg?.MaxBatchSize is { } mbs) npgsql.MaxBatchSize(mbs);
                        var shouldEnableRetries = dbCfg?.RetryEnabled == true && retryCount > 0;
                        if (shouldEnableRetries)
                        {
                            npgsql.EnableRetryOnFailure(
                                maxRetryCount: retryCount,
                                maxRetryDelay: TimeSpan.FromSeconds(maxRetryDelaySeconds),
                                errorCodesToAdd: null
                            );
                        }
                    });
                    if (!string.IsNullOrWhiteSpace(dbCfg?.PostgresServerVersion))
                        optionsBuilder.UseNpgsql(connection, contextOwnsConnection: false, o => o.SetPostgresVersion(new Version(dbCfg.PostgresServerVersion)));
                    break;
                case "mysql":
                    ServerVersion serverVersion;
                    if (!string.IsNullOrWhiteSpace(dbCfg?.MySqlServerVersion))
                    {
                        var st = "mariadb".Equals(dbCfg.MySqlServerType, StringComparison.OrdinalIgnoreCase)
                            ? ServerType.MariaDb
                            : ServerType.MySql;
                        serverVersion = ServerVersion.Parse(dbCfg.MySqlServerVersion, st);
                    }
                    else
                    {
                        serverVersion = ServerVersion.AutoDetect(connection.ConnectionString);
                    }

                    optionsBuilder.UseMySql(
                        connection,
                        serverVersion,
                        mySql =>
                        {
                            if (!string.IsNullOrWhiteSpace(migrationAssembly))
                                mySql.MigrationsAssembly(migrationAssembly);
                            if (commandTimeoutSeconds is { } to) mySql.CommandTimeout(to);
                            if (dbCfg?.MaxBatchSize is { } mbs) mySql.MaxBatchSize(mbs);
                            var shouldEnableRetries = dbCfg?.RetryEnabled == true && retryCount > 0;
                            if (shouldEnableRetries)
                            {
                                mySql.EnableRetryOnFailure(
                                    maxRetryCount: retryCount,
                                    maxRetryDelay: TimeSpan.FromSeconds(maxRetryDelaySeconds),
                                    errorNumbersToAdd: null
                                );
                            }
                        });
                    break;
                default:
                    throw new Exception($"Unknown or unsupported provider: {prov}");
            }

            if (interceptors != null) optionsBuilder.AddInterceptors(interceptors);
            T? t = Activator.CreateInstance(typeof(T), optionsBuilder.Options) as T;
            return t ?? throw new Exception("Unable to create SQL Instance");
        }

        /// <summary>
        /// Composes a list of interceptors, including default ones like <see cref="UtcSessionInterceptor"/> and <see cref="AutoIncrementConcurrencyInterceptor"/>.
        /// </summary>
        /// <param name="custom">A collection of custom interceptors provided by the caller.</param>
        /// <param name="useUtcSession">If true, adds the <see cref="UtcSessionInterceptor"/> to ensure UTC session time zone on supported databases (MySQL, PostgreSQL).</param>
        /// <returns>An <see cref="IEnumerable{IInterceptor}"/> containing both custom and default interceptors.</returns>
        private static IEnumerable<IInterceptor> ComposeInterceptors(IEnumerable<IInterceptor>? custom, bool useUtcSession)
        {
            var list = custom?.ToList() ?? new List<IInterceptor>();
            if (useUtcSession)
                list.Add(new UtcSessionInterceptor());
            list.Add(new AutoIncrementConcurrencyInterceptor());
            return list;
        }

        /// <summary>
        /// Creates a <see cref="DbContext"/> instance with detailed connection parameters.
        /// </summary>
        /// <typeparam name="T">The type of <see cref="DbContext"/> to create.</typeparam>
        /// <param name="connectionString">The database connection string.</param>
        /// <param name="useAzure">If true, enables Azure authentication for SQL Server.</param>
        /// <param name="useManagedIdentity">If true, uses Azure Managed Identity for authentication. Requires <paramref name="useAzure"/> to be true.</param>
        /// <param name="tenantId">The Azure Tenant ID. Required for Service Principal authentication.</param>
        /// <param name="clientId">The Azure Client ID (Application ID). Used for Managed Identity (if specified) or Service Principal authentication.</param>
        /// <param name="clientSecret">The Azure Client Secret. Required for Service Principal authentication.</param>
        /// <param name="provider">The database provider type (e.g., 'sqlserver', 'postgresql', 'mysql').</param>
        /// <param name="interceptors">An optional collection of <see cref="IInterceptor"/> to be applied to the <see cref="DbContext"/>.</param>
        /// <param name="migrationAssembly">The name of the assembly containing the migrations.</param>
        /// <param name="retryCount">The maximum number of retry attempts for transient failures (SQL Server only).</param>
        /// <param name="maxRetryDelaySeconds">The maximum delay between retry attempts (SQL Server only).</param>
        /// <param name="commandTimeoutSeconds">The command timeout in seconds. Set to null to skip explicit setting.</param>
        /// <param name="dbCfg">Optional <see cref="DbConnectionInfo"/> for additional settings like compatibility level or server version.</param>
        /// <returns>A new instance of <typeparamref name="T"/>.</returns>
        /// <exception cref="ArgumentException">Thrown if Azure authentication parameters are incomplete.</exception>
        /// <exception cref="Exception">Thrown if the provider is unknown or the <see cref="DbContext"/> instance cannot be created.</exception>
        public static T CreateDbContext<T>(
           string connectionString,
           bool useAzure = false,
           bool useManagedIdentity = false,
           string? tenantId = null,
           string? clientId = null,
           string? clientSecret = null,
           string? provider = null,
           IEnumerable<IInterceptor>? interceptors = null, //optional interceptors passed to DbContextOptionsBuilder
           string? migrationAssembly = null,
           int retryCount = 5,             // intended for azure only
           int maxRetryDelaySeconds = 30,  // intended for azure only
           int? commandTimeoutSeconds = 60, //Set null to skip.
           DbConnectionInfo? dbCfg = null
        )
        where T : DbContext
        {
            var prov = NormalizeProvider(provider);
            if (prov == "sqlserver")
            {
                var connection = CreateSqlServerConnection(connectionString, useAzure, useManagedIdentity, tenantId, clientId, clientSecret);
                try
                {
                    return CreateContextWithConnection<T>(connection, useAzure, prov, interceptors, migrationAssembly,
                        retryCount, maxRetryDelaySeconds, commandTimeoutSeconds, dbCfg, ownsSqlConnection: true);
                }
                catch
                {
                    connection.Dispose();
                    throw;
                }
            }

            var optionsBuilder = new DbContextOptionsBuilder<T>();
            switch (prov)
            {
                case "postgresql":
                    optionsBuilder.UseNpgsql(connectionString, npgsql =>
                    {
                        if (!string.IsNullOrWhiteSpace(migrationAssembly))
                            npgsql.MigrationsAssembly(migrationAssembly);
                        if (commandTimeoutSeconds is { } to) npgsql.CommandTimeout(to);
                        if (dbCfg?.MaxBatchSize is { } mbs) npgsql.MaxBatchSize(mbs);

                        var shouldEnableRetries = dbCfg?.RetryEnabled == true && retryCount > 0;
                        if (shouldEnableRetries)
                        {
                            npgsql.EnableRetryOnFailure(
                                maxRetryCount: retryCount,
                                maxRetryDelay: TimeSpan.FromSeconds(maxRetryDelaySeconds),
                                errorCodesToAdd: null
                            );
                        }
                    });
                    // Apply version separately if provided
                    if (!string.IsNullOrWhiteSpace(dbCfg?.PostgresServerVersion))
                    {
                        optionsBuilder.UseNpgsql(connectionString, o => o.SetPostgresVersion(new Version(dbCfg.PostgresServerVersion)));
                    }
                    break;
                case "mysql": //version 8.0 is bare minimum for Pomelo, lesser versions require different migration output
                    ServerVersion serverVersion;
                    if (!string.IsNullOrWhiteSpace(dbCfg?.MySqlServerVersion))
                    {
                        var st = "mariadb".Equals(dbCfg.MySqlServerType, StringComparison.OrdinalIgnoreCase)
                            ? ServerType.MariaDb
                            : ServerType.MySql;
                        serverVersion = ServerVersion.Parse(dbCfg.MySqlServerVersion, st);
                    }
                    else
                    {
                        serverVersion = ServerVersion.AutoDetect(connectionString);
                    }

                    optionsBuilder.UseMySql(
                        connectionString,
                        serverVersion,
                        mySql =>
                        {
                            if (!string.IsNullOrWhiteSpace(migrationAssembly))
                                mySql.MigrationsAssembly(migrationAssembly);
                            if (commandTimeoutSeconds is { } to) mySql.CommandTimeout(to);
                            if (dbCfg?.MaxBatchSize is { } mbs) mySql.MaxBatchSize(mbs);

                            var shouldEnableRetries = dbCfg?.RetryEnabled == true && retryCount > 0;
                            if (shouldEnableRetries)
                            {
                                mySql.EnableRetryOnFailure(
                                    maxRetryCount: retryCount,
                                    maxRetryDelay: TimeSpan.FromSeconds(maxRetryDelaySeconds),
                                    errorNumbersToAdd: null
                                );
                            }
                        });
                        break;
                default:
                    throw new Exception($"Unknown or unsupported provider: {prov}");
            }
            if (interceptors != null) optionsBuilder.AddInterceptors(interceptors);
            T? t = Activator.CreateInstance(typeof(T), optionsBuilder.Options) as T;
            return t ?? throw new Exception("Unable to create SQL Instance");
        }

        /// <summary>
        /// Normalizes a provider name string to a standard internal representation.
        /// </summary>
        /// <param name="raw">The raw provider name string from the configuration.</param>
        /// <returns>A normalized provider name ('sqlserver', 'postgresql', or 'mysql').</returns>
        /// <exception cref="Exception">Thrown if the provider name is unknown or unsupported.</exception>
        public static string NormalizeProvider(string? raw)
        {
            raw = raw ?? string.Empty;
            return raw.Trim().ToLowerInvariant() switch
            {
                "" or "sqlserver" or "mssql" or "mssqldb" => "sqlserver",
                "postgres" or "postgresql" or "pgsql" or "pg" => "postgresql",
                "mysql" or "mariadb" => "mysql",
                _ => throw new Exception($"Unknown provider: {raw}")
            };
        }

        /// <summary>
        /// Creates a <see cref="DbContext"/> instance specifically configured for migrations.
        /// This locates the migration assembly based on the specified factory type.
        /// </summary>
        /// <remarks>
        /// Migrations are often run from a dedicated migration project (e.g., 'MyDbCtx.Migrate') rather than the core data-model project.
        /// To ensure that database settings and <c>appsettings.json</c> are correctly loaded from the migration project's environment,
        /// the <typeparamref name="TFactory"/> type (typically a class within the migration project) is used to resolve the correct
        /// assembly and its associated resources.
        /// </remarks>
        /// <typeparam name="TContext">The type of <see cref="DbContext"/> to be migrated.</typeparam>
        /// <typeparam name="TFactory">The type of the factory or startup class in the migration project, used to locate the migration assembly.</typeparam>
        /// <param name="configuration">The <see cref="IConfiguration"/> instance.</param>
        /// <param name="connName">The connection name in the configuration.</param>
        /// <returns>A new instance of <typeparamref name="TContext"/>.</returns>
        public static TContext CreateDbContextForMigrations<TContext, TFactory>(IConfiguration configuration, string connName) where TContext : DbContext
        {
            return CreateDbContext<TContext>(configuration, connName, migrationAssembly: typeof(TFactory).Assembly.GetName().Name);
        }

        /// <summary>
        /// Builds an administrative connection string (e.g., connecting to 'master' on SQL Server or 'postgres' on PostgreSQL)
        /// based on a standard application connection string. This is useful for database creation or maintenance tasks.
        /// </summary>
        /// <param name="configuration">The <see cref="IConfiguration"/> instance.</param>
        /// <param name="configName">The name of the connection configuration. If empty, uses 'DefaultAppConnName'.</param>
        /// <returns>A connection string configured for administrative access.</returns>
        /// <exception cref="Exception">Thrown if configuration or the connection string is missing.</exception>
        public static string BuildAdminConnectionString(IConfiguration configuration, string configName = "")
        {
            if (string.IsNullOrWhiteSpace(configName))
            {
                var dbConnName = configuration["DefaultAppConnName"];
                if (string.IsNullOrWhiteSpace(dbConnName))
                    throw new Exception("DefaultAppConnName missing or no value in config file !");
                configName = dbConnName;
            }
            var dbCfg = DbConnectionCfg.Get(configuration, configName);
            if (dbCfg == null || string.IsNullOrWhiteSpace(dbCfg.ConnectionString))
                throw new Exception("DbConfig for " + configName + " is missing !");
            return BuildProviderAdminConnectionString(dbCfg.ConnectionString, dbCfg.Provider);
        }

        /// <summary>
        /// Provider-specific logic to modify a connection string for administrative access.
        /// Swaps the database name to 'master' (SQL Server), 'postgres' (PostgreSQL), or empty (MySQL).
        /// </summary>
        /// <param name="connectionString">The original connection string.</param>
        /// <param name="provider">The provider name.</param>
        /// <returns>The modified connection string.</returns>
        /// <exception cref="Exception">Thrown if the provider is unknown or unsupported.</exception>
        private static string BuildProviderAdminConnectionString(string connectionString, string? provider)
        {
            var prov = NormalizeProvider(provider);
            switch (prov)
            {
                case "sqlserver":
                    var sql = new SqlConnectionStringBuilder(connectionString)
                    {
                        InitialCatalog = "master"
                    };
                    return sql.ConnectionString;
                case "postgresql":
                    var csb = new Npgsql.NpgsqlConnectionStringBuilder(connectionString)
                    {
                        Database = "postgres"
                    };
                    return csb.ConnectionString;
                case "mysql":
                    // MySQL is more slippery here.
                    // Often use the same server / user credentials, optionally clear DB name
                    // or switch to a configured admin database if you later support that.
                    var my = new MySqlConnector.MySqlConnectionStringBuilder(connectionString);
                    if (!string.IsNullOrWhiteSpace(my.Database))
                        my.Database = string.Empty;
                    return my.ConnectionString;
                default:
                    throw new Exception($"Unknown or unsupported provider: {prov}");
            }
        }
    }

}
