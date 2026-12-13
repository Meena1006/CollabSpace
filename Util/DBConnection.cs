using System.Data;
using Microsoft.Data.SqlClient;

namespace CollabSpace.Util
{
    /// <summary>
    /// Manages ADO.NET database connectivity for SQL Server.
    /// </summary>
    public static class DBConnection
    {
        //Some important classes provided by Microsoft.Data.SqlClient e.g. SqlConnection
        private static SqlConnection? _connection;
        private static readonly object _lock = new();

        /// <summary>
        /// Returns a singleton SqlConnection instance or opens it if closed.
        /// </summary>
        public static SqlConnection GetConnection()
        {
            lock (_lock)
            {
                if (_connection == null)
                {
                    var connStr = PropertyUtil.GetPropertyString();
                    _connection = new SqlConnection(connStr);
                }

                if (_connection.State == ConnectionState.Closed || _connection.State == ConnectionState.Broken)
                {
                    try
                    {
                        _connection.Open();
                    }
                    catch (SqlException)
                    {
                        // In disconnected/mocked mode, return unopened connection
                    }
                }

                return _connection;
            }
        }

        private static bool? _isDbOnline;

        /// <summary>
        /// Checks whether the SQL Server instance is reachable. Cached after first check.
        /// </summary>
        public static bool IsDatabaseOnline()
        {
            if (_isDbOnline.HasValue) return _isDbOnline.Value;

            try
            {
                var builder = new SqlConnectionStringBuilder(PropertyUtil.GetPropertyString())
                {
                    ConnectTimeout = 2
                };
                using var testConn = new SqlConnection(builder.ConnectionString);
                testConn.Open();
                _isDbOnline = true;
            }
            catch
            {
                _isDbOnline = false;
            }

            return _isDbOnline.Value;
        }
        public static SqlConnection CreateNewConnection()
        {
            var connStr = PropertyUtil.GetPropertyString();
            return new SqlConnection(connStr);
        }

        /// <summary>
        /// Explicitly closes and resets the static connection.
        /// </summary>
        public static void CloseConnection()
        {
            lock (_lock)
            {
                if (_connection != null)
                {
                    if (_connection.State != ConnectionState.Closed)
                    {
                        _connection.Close();
                    }
                    _connection.Dispose();
                    _connection = null;
                }
            }
        }
    }
}
