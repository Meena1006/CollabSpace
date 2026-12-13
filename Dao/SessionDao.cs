using System.Collections.Concurrent;
using System.Data;
using Microsoft.Data.SqlClient;
using CollabSpace.Entity;
using CollabSpace.Util;

namespace CollabSpace.Dao
{
    public class SessionDao : ISessionDao
    {
        private static readonly ConcurrentDictionary<int, Session> _inMemoryStore = new();
        private static int _nextId = 13;

        static SessionDao()
        {
            var seedSessions = new[]
            {
                new Session(1, 1, 1, DateTime.UtcNow.AddMinutes(-60), DateTime.UtcNow.AddSeconds(-5), "Active"),
                new Session(2, 1, 2, DateTime.UtcNow.AddMinutes(-55), DateTime.UtcNow.AddSeconds(-12), "Active"),
                new Session(3, 1, 3, DateTime.UtcNow.AddMinutes(-40), DateTime.UtcNow.AddSeconds(-20), "Active"),
                new Session(4, 2, 2, DateTime.UtcNow.AddMinutes(-90), DateTime.UtcNow.AddSeconds(-35), "Active"),
                new Session(5, 2, 4, DateTime.UtcNow.AddMinutes(-80), DateTime.UtcNow.AddSeconds(-45), "Active"),
                new Session(6, 3, 3, DateTime.UtcNow.AddMinutes(-70), DateTime.UtcNow.AddSeconds(-15), "Active"),
                new Session(7, 3, 5, DateTime.UtcNow.AddMinutes(-65), DateTime.UtcNow.AddSeconds(-10), "Active"),
                new Session(8, 4, 1, DateTime.UtcNow.AddMinutes(-30), DateTime.UtcNow.AddSeconds(-25), "Active"),
                new Session(9, 5, 4, DateTime.UtcNow.AddMinutes(-20), DateTime.UtcNow.AddSeconds(-30), "Active"),
                new Session(10, 6, 5, DateTime.UtcNow.AddHours(-2), DateTime.UtcNow.AddMinutes(-5), "Idle"),
                new Session(11, 7, 6, DateTime.UtcNow.AddHours(-5), DateTime.UtcNow.AddHours(-4), "Closed"),
                new Session(12, 8, 7, DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddMinutes(-3), "Expired")
            };
            foreach (var s in seedSessions) _inMemoryStore[s.SessionID] = s;
        }

        public int CreateSession(Session session)
        {
            ArgumentNullException.ThrowIfNull(session);

            if (!DBConnection.IsDatabaseOnline())
            {
                var id = Interlocked.Increment(ref _nextId);
                session.SessionID = id;
                _inMemoryStore[id] = session;
                return id;
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = @"
                INSERT INTO dbo.Sessions (DocumentID, UserID, ConnectedAt, LastSeenAt, Status)
                VALUES (@DocumentID, @UserID, @ConnectedAt, @LastSeenAt, @Status);
                SELECT CAST(SCOPE_IDENTITY() AS INT);";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = session.DocumentID;
            cmd.Parameters.Add("@UserID", SqlDbType.Int).Value = session.UserID;
            cmd.Parameters.Add("@ConnectedAt", SqlDbType.DateTime2).Value = session.ConnectedAt;
            cmd.Parameters.Add("@LastSeenAt", SqlDbType.DateTime2).Value = session.LastSeenAt;
            cmd.Parameters.Add("@Status", SqlDbType.NVarChar, 20).Value = session.Status;

            var newId = (int)cmd.ExecuteScalar();
            session.SessionID = newId;
            return newId;
        }

        public Session? GetSessionById(int sessionId)
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                _inMemoryStore.TryGetValue(sessionId, out var session);
                return session;
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = "SELECT SessionID, DocumentID, UserID, ConnectedAt, LastSeenAt, Status FROM dbo.Sessions WHERE SessionID = @SessionID;";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@SessionID", SqlDbType.Int).Value = sessionId;

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return new Session(
                    reader.GetInt32(0),
                    reader.GetInt32(1),
                    reader.GetInt32(2),
                    reader.GetDateTime(3),
                    reader.GetDateTime(4),
                    reader.GetString(5));
            }
            return null;
        }

        public List<Session> GetSessionsByDocument(int documentId)
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                return _inMemoryStore.Values.Where(s => s.DocumentID == documentId).OrderBy(s => s.SessionID).ToList();
            }

            var sessions = new List<Session>();
            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = "SELECT SessionID, DocumentID, UserID, ConnectedAt, LastSeenAt, Status FROM dbo.Sessions WHERE DocumentID = @DocumentID ORDER BY SessionID ASC;";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = documentId;
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                sessions.Add(new Session(
                    reader.GetInt32(0),
                    reader.GetInt32(1),
                    reader.GetInt32(2),
                    reader.GetDateTime(3),
                    reader.GetDateTime(4),
                    reader.GetString(5)));
            }
            return sessions;
        }

        public List<Session> GetSessionsByStatus(string status)
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                return _inMemoryStore.Values
                    .Where(s => string.Equals(s.Status, status, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(s => s.SessionID)
                    .ToList();
            }

            var sessions = new List<Session>();
            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = "SELECT SessionID, DocumentID, UserID, ConnectedAt, LastSeenAt, Status FROM dbo.Sessions WHERE Status = @Status ORDER BY SessionID ASC;";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@Status", SqlDbType.NVarChar, 20).Value = status;
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                sessions.Add(new Session(
                    reader.GetInt32(0),
                    reader.GetInt32(1),
                    reader.GetInt32(2),
                    reader.GetDateTime(3),
                    reader.GetDateTime(4),
                    reader.GetString(5)));
            }
            return sessions;
        }

        public List<Session> GetAllSessions()
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                return _inMemoryStore.Values.OrderBy(s => s.SessionID).ToList();
            }

            var sessions = new List<Session>();
            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = "SELECT SessionID, DocumentID, UserID, ConnectedAt, LastSeenAt, Status FROM dbo.Sessions ORDER BY SessionID ASC;";
            using var cmd = new SqlCommand(sql, conn);
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                sessions.Add(new Session(
                    reader.GetInt32(0),
                    reader.GetInt32(1),
                    reader.GetInt32(2),
                    reader.GetDateTime(3),
                    reader.GetDateTime(4),
                    reader.GetString(5)));
            }
            return sessions;
        }

        public bool UpdateSession(Session session)
        {
            ArgumentNullException.ThrowIfNull(session);

            if (!DBConnection.IsDatabaseOnline())
            {
                _inMemoryStore[session.SessionID] = session;
                return true;
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = @"
                UPDATE dbo.Sessions
                SET LastSeenAt = @LastSeenAt, Status = @Status
                WHERE SessionID = @SessionID;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@SessionID", SqlDbType.Int).Value = session.SessionID;
            cmd.Parameters.Add("@LastSeenAt", SqlDbType.DateTime2).Value = session.LastSeenAt;
            cmd.Parameters.Add("@Status", SqlDbType.NVarChar, 20).Value = session.Status;

            return cmd.ExecuteNonQuery() > 0;
        }

        public bool UpdateHeartbeat(int sessionId, DateTime lastSeenAt)
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                if (_inMemoryStore.TryGetValue(sessionId, out var session) && session.Status == "Active")
                {
                    session.LastSeenAt = lastSeenAt;
                    return true;
                }
                return false;
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = "UPDATE dbo.Sessions SET LastSeenAt = @LastSeenAt WHERE SessionID = @SessionID AND Status = 'Active';";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@SessionID", SqlDbType.Int).Value = sessionId;
            cmd.Parameters.Add("@LastSeenAt", SqlDbType.DateTime2).Value = lastSeenAt;

            return cmd.ExecuteNonQuery() > 0;
        }

        public bool CloseSession(int sessionId)
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                if (_inMemoryStore.TryGetValue(sessionId, out var session))
                {
                    session.Status = "Closed";
                    return true;
                }
                return false;
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = "UPDATE dbo.Sessions SET Status = 'Closed' WHERE SessionID = @SessionID;";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@SessionID", SqlDbType.Int).Value = sessionId;

            return cmd.ExecuteNonQuery() > 0;
        }
    }
}
