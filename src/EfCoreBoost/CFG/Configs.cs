using Microsoft.Extensions.Configuration;
using System.Globalization;

namespace EfCore.Boost.CFG
{
    public static class ConnectionStringCfg
    {
        public static string? Get(IConfiguration configuration, string cfgName)
        {
            if (configuration == null) throw new ArgumentNullException(nameof(configuration));
            if (string.IsNullOrWhiteSpace(cfgName)) return null;
            var v = configuration.GetSection("ConnectionStrings")[cfgName];
            return string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        }
    }

    public static class DbConnectionCfg
    {
        public static DbConnectionInfo? Get(IConfiguration configuration, string cfgName)
        {
            if (configuration == null) throw new ArgumentNullException(nameof(configuration));
            if (string.IsNullOrWhiteSpace(cfgName)) return null;
            var s = configuration.GetSection("DBConnections").GetSection(cfgName);
            if (!s.Exists()) return null;
            var ret = new DbConnectionInfo
            {
                ConnectionString = CfgRead.Str(s, "ConnectionString") ?? string.Empty,
                Provider = CfgRead.Str(s, "Provider") ?? string.Empty,
                UseAzure = CfgRead.Bool(s, "UseAzure") ?? false,
                UseManagedIdentity = CfgRead.Bool(s, "UseManagedIdentity") ?? false,
                AzureTenantId = CfgRead.Str(s, "AzureTenantId") ?? string.Empty,
                AzureClientId = CfgRead.Str(s, "AzureClientId") ?? string.Empty,
                AzureClientSecret = CfgRead.Str(s, "AzureClientSecret") ?? string.Empty,
                CommandTimeoutSeconds = CfgRead.Int(s, "CommandTimeoutSeconds")
            };
            ret.RetryEnabled = CfgRead.Bool(s, "RetryEnabled") ?? ret.RetryEnabled;
            ret.RetryCount = CfgRead.Int(s, "RetryCount") ?? CfgRead.Int(s, "MaxRetryCount") ?? ret.RetryCount;
            ret.MaxRetryDelaySeconds = CfgRead.Int(s, "RetryDelaySeconds") ?? CfgRead.Int(s, "MaxRetryDelaySeconds") ?? ret.MaxRetryDelaySeconds;
            ret.MaxBatchSize = CfgRead.Int(s, "MaxBatchSize");
            ret.UseUtcSessionTimeZone = CfgRead.Bool(s, "UseUtcSessionTimeZone") ?? ret.UseUtcSessionTimeZone;

            // Driver specific
            var sqlServerSection = s.GetSection("SqlServer");
            if (sqlServerSection.Exists())
            {
                ret.SqlServerCompatibilityLevel = CfgRead.Int(sqlServerSection, "CompatibilityLevel");
            }

            var postgresSection = s.GetSection("Postgres");
            if (postgresSection.Exists())
            {
                ret.PostgresServerVersion = CfgRead.Str(postgresSection, "ServerVersion");
            }

            var mySqlSection = s.GetSection("MySql");
            if (mySqlSection.Exists())
            {
                ret.MySqlServerVersion = CfgRead.Str(mySqlSection, "ServerVersion");
                ret.MySqlServerType = CfgRead.Str(mySqlSection, "ServerType");
            }

            return ret;
        }
    }

    internal static class CfgRead
    {
        public static string? Str(IConfigurationSection s, string key)
        {
            var v = s[key];
            if (string.IsNullOrWhiteSpace(v)) return null;
            return v.Trim();
        }

        public static bool? Bool(IConfigurationSection s, string key)
        {
            var v = Str(s, key);
            if (v == null) return null;
            if (bool.TryParse(v, out var b)) return b;
            if (v == "1") return true;
            if (v == "0") return false;
            return null;
        }

        public static int? Int(IConfigurationSection s, string key)
        {
            var v = Str(s, key);
            if (v == null) return null;
            if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i)) return i;
            return null;
        }
    }

    public sealed class DbConnectionInfo
    {
        public string ConnectionString { get; set; } = string.Empty;
        public bool UseAzure { get; set; }
        public bool UseManagedIdentity { get; set; }
        public string AzureTenantId { get; set; } = string.Empty;
        public string AzureClientId { get; set; } = string.Empty;
        public string AzureClientSecret { get; set; } = string.Empty;
        public string Provider { get; set; } = string.Empty; // SqlServer, Postgres, MySql
        public int? CommandTimeoutSeconds { get; set; }
        public bool? RetryEnabled { get; set; }
        public int? RetryCount { get; set; } = 5;
        public int? MaxRetryDelaySeconds { get; set; } = 30;
        public int? MaxBatchSize { get; set; }
        public bool UseUtcSessionTimeZone { get; set; } = true;

        // Driver specific
        public int? SqlServerCompatibilityLevel { get; set; }
        public string? PostgresServerVersion { get; set; }
        public string? MySqlServerVersion { get; set; }
        public string? MySqlServerType { get; set; }
    }
}
