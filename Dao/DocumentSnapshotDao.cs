using System.Collections.Concurrent;
using System.Data;
using Microsoft.Data.SqlClient;
using CollabSpace.Entity;
using CollabSpace.Util;

namespace CollabSpace.Dao
{
    public class DocumentSnapshotDao : IDocumentSnapshotDao
    {
        private static readonly ConcurrentDictionary<int, DocumentSnapshot> _inMemoryStore = new();
        private static int _nextId = 11;

        static DocumentSnapshotDao()
        {
            var seedSnapshots = new[]
            {
                new DocumentSnapshot(1, 1, "# CollabSpace Architecture\n\nVersion 1.0 initial baseline snapshot.\nCollaborative editing with bounded channels and OT.", DateTime.UtcNow.AddDays(-5)),
                new DocumentSnapshot(2, 1, "# CollabSpace Architecture\n\nVersion 2.0 with detailed latency benchmarks and heartbeat cleanup.", DateTime.UtcNow.AddDays(-2)),
                new DocumentSnapshot(3, 2, "# OT Specification\n\nDefines transformation matrix for concurrent Insert and Delete operations.", DateTime.UtcNow.AddDays(-4)),
                new DocumentSnapshot(4, 3, "# Database DDL Guide\n\n5 normalized tables with indexes, constraints, and audit trails.", DateTime.UtcNow.AddDays(-3)),
                new DocumentSnapshot(5, 4, "# Backend Roadmap\n\nMilestones for sprint delivery across 4 cycles.", DateTime.UtcNow.AddDays(-2)),
                new DocumentSnapshot(6, 5, "# Event Channel Optimization\n\nBounded channels with dropping-oldest or wait strategies.", DateTime.UtcNow.AddDays(-1)),
                new DocumentSnapshot(7, 6, "# Session Management Protocol\n\nPeriodicTimer running every 30s; 120s inactivity threshold.", DateTime.UtcNow.AddHours(-12)),
                new DocumentSnapshot(8, 7, "# Document Range Locking\n\nGranular section locking for non-conflicting multi-user sections.", DateTime.UtcNow.AddHours(-8)),
                new DocumentSnapshot(9, 8, "# Latency Benchmark Report\n\nTargeting sub-300ms propagation for 30 concurrent editors.", DateTime.UtcNow.AddHours(-4)),
                new DocumentSnapshot(10, 9, "# Security and Data Governance\n\nRole-based authorization and parameterized query enforcement.", DateTime.UtcNow.AddHours(-1))
            };
            foreach (var s in seedSnapshots) _inMemoryStore[s.SnapshotID] = s;
        }

        public int CreateSnapshot(DocumentSnapshot snapshot)
        {
            ArgumentNullException.ThrowIfNull(snapshot);

            if (!DBConnection.IsDatabaseOnline())
            {
                var id = Interlocked.Increment(ref _nextId);
                snapshot.SnapshotID = id;
                _inMemoryStore[id] = snapshot;
                return id;
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = @"
                INSERT INTO dbo.DocumentSnapshots (DocumentID, SnapshotContent, TakenAt)
                VALUES (@DocumentID, @SnapshotContent, @TakenAt);
                SELECT CAST(SCOPE_IDENTITY() AS INT);";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = snapshot.DocumentID;
            cmd.Parameters.Add("@SnapshotContent", SqlDbType.NVarChar, -1).Value = snapshot.SnapshotContent;
            cmd.Parameters.Add("@TakenAt", SqlDbType.DateTime2).Value = snapshot.TakenAt;

            var newId = (int)cmd.ExecuteScalar();
            snapshot.SnapshotID = newId;
            return newId;
        }

        public DocumentSnapshot? GetLatestSnapshot(int documentId)
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                return _inMemoryStore.Values
                    .Where(s => s.DocumentID == documentId)
                    .OrderByDescending(s => s.TakenAt)
                    .ThenByDescending(s => s.SnapshotID)
                    .FirstOrDefault();
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = @"
                SELECT TOP 1 SnapshotID, DocumentID, SnapshotContent, TakenAt
                FROM dbo.DocumentSnapshots
                WHERE DocumentID = @DocumentID
                ORDER BY TakenAt DESC, SnapshotID DESC;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = documentId;

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return new DocumentSnapshot(
                    reader.GetInt32(0),
                    reader.GetInt32(1),
                    reader.GetString(2),
                    reader.GetDateTime(3));
            }
            return null;
        }

        public DocumentSnapshot? GetSnapshotById(int snapshotId)
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                _inMemoryStore.TryGetValue(snapshotId, out var snap);
                return snap;
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = @"
                SELECT SnapshotID, DocumentID, SnapshotContent, TakenAt
                FROM dbo.DocumentSnapshots
                WHERE SnapshotID = @SnapshotID;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@SnapshotID", SqlDbType.Int).Value = snapshotId;

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return new DocumentSnapshot(
                    reader.GetInt32(0),
                    reader.GetInt32(1),
                    reader.GetString(2),
                    reader.GetDateTime(3));
            }
            return null;
        }

        public List<DocumentSnapshot> GetSnapshotsByDocument(int documentId)
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                return _inMemoryStore.Values
                    .Where(s => s.DocumentID == documentId)
                    .OrderByDescending(s => s.TakenAt)
                    .ToList();
            }

            var list = new List<DocumentSnapshot>();
            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = @"
                SELECT SnapshotID, DocumentID, SnapshotContent, TakenAt
                FROM dbo.DocumentSnapshots
                WHERE DocumentID = @DocumentID
                ORDER BY TakenAt DESC;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = documentId;

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new DocumentSnapshot(
                    reader.GetInt32(0),
                    reader.GetInt32(1),
                    reader.GetString(2),
                    reader.GetDateTime(3)));
            }
            return list;
        }
    }
}
