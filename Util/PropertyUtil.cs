using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace CollabSpace.Util
{
    /// <summary>
    /// Utility for loading database configuration from appsettings.json.
    /// </summary>
    public static class PropertyUtil
    {
        private static string? _cachedConnectionString;

        /// <summary>
        /// Reads database parameters from appsettings.json and constructs an ADO.NET connection string.
        /// </summary>
        public static string GetPropertyString()
        {
            if (!string.IsNullOrEmpty(_cachedConnectionString))
                return _cachedConnectionString;

            var configPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            if (!File.Exists(configPath))
            {
                // Fallback to project root if running from bin
                configPath = Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json");
            }

            if (!File.Exists(configPath))
            {
                // Default fallback connection string
                _cachedConnectionString = "Server=localhost;Database=collab_space_db;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=30;";
                return _cachedConnectionString;
            }

            try
            {
                var json = File.ReadAllText(configPath);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                if (root.TryGetProperty("DatabaseSettings", out var dbSettings))
                {
                    var builder = new SqlConnectionStringBuilder();

                    if (dbSettings.TryGetProperty("Server", out var server))
                        builder.DataSource = server.GetString() ?? "localhost";

                    if (dbSettings.TryGetProperty("Port", out var port) && port.GetInt32() != 1433)
                        builder.DataSource += $",{port.GetInt32()}";

                    if (dbSettings.TryGetProperty("DatabaseName", out var db))
                        builder.InitialCatalog = db.GetString() ?? "collab_space_db";

                    if (dbSettings.TryGetProperty("IntegratedSecurity", out var isIntegrated) && isIntegrated.GetBoolean())
                    {
                        builder.IntegratedSecurity = true;
                    }
                    else
                    {
                        if (dbSettings.TryGetProperty("UserId", out var user))
                            builder.UserID = user.GetString() ?? "sa";
                        if (dbSettings.TryGetProperty("Password", out var pwd))
                            builder.Password = pwd.GetString() ?? "";
                    }

                    if (dbSettings.TryGetProperty("TrustServerCertificate", out var trust))
                        builder.TrustServerCertificate = trust.GetBoolean();

                    if (dbSettings.TryGetProperty("ConnectTimeout", out var timeout))
                        builder.ConnectTimeout = timeout.GetInt32();

                    _cachedConnectionString = builder.ConnectionString;
                    return _cachedConnectionString;
                }
            }
            catch
            {
                // If parsing fails, fall back to standard local connection
            }

            _cachedConnectionString = "Server=localhost;Database=collab_space_db;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=30;";
            return _cachedConnectionString;
        }

        public static void SetConnectionString(string connectionString)
        {
            _cachedConnectionString = connectionString;
        }
    }
}
