using System.Collections.Concurrent;
using System.Data;
using Microsoft.Data.SqlClient;
using CollabSpace.Entity;
using CollabSpace.Exceptions;
using CollabSpace.Util;

namespace CollabSpace.Dao
{
    public class DocumentDao : IDocumentDao
    {
        public bool SupportsCrossProcessCollaboration => DBConnection.IsDatabaseOnline();

        private static readonly ConcurrentDictionary<int, Document> _inMemoryStore = new();
        private static int _nextId = 11;

        static DocumentDao()
        {
            var seedDocs = new[]
            {
                new Document(1, "CollabSpace System Architecture and Design Document", 1, DateTime.UtcNow.AddDays(-10), true),
                new Document(2, "Real-Time Operational Transformation Specifications", 2, DateTime.UtcNow.AddDays(-9), true),
                new Document(3, "Sprint 1 Database Design & DDL Guide", 3, DateTime.UtcNow.AddDays(-8), true),
                new Document(4, "Inkwell Collaborative Backend Roadmap", 1, DateTime.UtcNow.AddDays(-7), true),
                new Document(5, "High Throughput Event Channel Optimization", 4, DateTime.UtcNow.AddDays(-6), true),
                new Document(6, "Distributed Session Management & Heartbeat Protocol", 5, DateTime.UtcNow.AddDays(-5), true),
                new Document(7, "Document Locking & Concurrency Control", 6, DateTime.UtcNow.AddDays(-4), true),
                new Document(8, "Benchmarking 30 Editors Latency Report", 7, DateTime.UtcNow.AddDays(-3), true),
                new Document(9, "Security & Data Governance Handbook", 8, DateTime.UtcNow.AddDays(-2), true),
                new Document(10, "Team Onboarding and Code Conventions", 9, DateTime.UtcNow.AddDays(-1), true)
            };
            foreach (var d in seedDocs) _inMemoryStore[d.DocumentID] = d;
        }

        public int CreateDocument(Document document)
        {
            ArgumentNullException.ThrowIfNull(document);

            if (!DBConnection.IsDatabaseOnline())
            {
                var id = Interlocked.Increment(ref _nextId);
                document.DocumentID = id;
                _inMemoryStore[id] = document;
                return id;
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = @"
                INSERT INTO dbo.Documents (Title, OwnerID, CreatedAt, IsCollaborative, Content, Revision)
                VALUES (@Title, @OwnerID, @CreatedAt, @IsCollaborative, @Content, @Revision);
                SELECT CAST(SCOPE_IDENTITY() AS INT);";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@Title", SqlDbType.NVarChar, 150).Value = document.Title;
            cmd.Parameters.Add("@OwnerID", SqlDbType.Int).Value = document.OwnerID;
            cmd.Parameters.Add("@CreatedAt", SqlDbType.DateTime2).Value = document.CreatedAt;
            cmd.Parameters.Add("@IsCollaborative", SqlDbType.Bit).Value = document.IsCollaborative;
            cmd.Parameters.Add("@Content", SqlDbType.NVarChar, -1).Value = document.Content;
            cmd.Parameters.Add("@Revision", SqlDbType.BigInt).Value = document.Revision;

            var newId = (int)cmd.ExecuteScalar();
            document.DocumentID = newId;
            return newId;
        }

        public Document? GetDocumentById(int documentId)
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                _inMemoryStore.TryGetValue(documentId, out var doc);
                return doc;
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = "SELECT DocumentID, Title, OwnerID, CreatedAt, IsCollaborative, Content, Revision FROM dbo.Documents WHERE DocumentID = @DocumentID;";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = documentId;

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return ReadDocument(reader);
            }
            return null;
        }

        public long GetDocumentRevision(int documentId)
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                if (_inMemoryStore.TryGetValue(documentId, out var document))
                    return document.Revision;
                throw new DocumentNotFoundException(documentId);
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();
            const string sql = "SELECT Revision FROM dbo.Documents WHERE DocumentID = @DocumentID;";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = documentId;
            var result = cmd.ExecuteScalar();
            if (result == null || result == DBNull.Value)
                throw new DocumentNotFoundException(documentId);
            return (long)result;
        }

        public List<Document> GetAllDocuments()
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                return _inMemoryStore.Values.OrderBy(d => d.DocumentID).ToList();
            }

            var docs = new List<Document>();
            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = "SELECT DocumentID, Title, OwnerID, CreatedAt, IsCollaborative, Content, Revision FROM dbo.Documents ORDER BY DocumentID ASC;";
            using var cmd = new SqlCommand(sql, conn);
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                docs.Add(ReadDocument(reader));
            }
            return docs;
        }

        

        public bool UpdateDocument(Document document)
        {
            ArgumentNullException.ThrowIfNull(document);

            if (!DBConnection.IsDatabaseOnline())
            {
                _inMemoryStore[document.DocumentID] = document;
                return true;
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = "UPDATE dbo.Documents SET Title = @Title, IsCollaborative = @IsCollaborative WHERE DocumentID = @DocumentID;";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = document.DocumentID;
            cmd.Parameters.Add("@Title", SqlDbType.NVarChar, 150).Value = document.Title;
            cmd.Parameters.Add("@IsCollaborative", SqlDbType.Bit).Value = document.IsCollaborative;

            return cmd.ExecuteNonQuery() > 0;
        }

        public bool UpdateDocumentContent(int documentId, string content)
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                if (!_inMemoryStore.TryGetValue(documentId, out var document))
                    return false;
                document.Content = content;
                document.Revision++;
                return true;
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();
            const string sql = "UPDATE dbo.Documents SET Content = @Content, Revision = Revision + 1 WHERE DocumentID = @DocumentID;";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = documentId;
            cmd.Parameters.Add("@Content", SqlDbType.NVarChar, -1).Value = content ?? string.Empty;
            return cmd.ExecuteNonQuery() > 0;
        }

        public bool DeleteDocument(int documentId)
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                return _inMemoryStore.TryRemove(documentId, out _);
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();
            using var tx = conn.BeginTransaction(IsolationLevel.Serializable);
            try
            {
                DeleteDocumentRows(conn, tx, "dbo.EditOperations", documentId);
                DeleteDocumentRows(conn, tx, "dbo.DocumentSectionLocks", documentId);
                DeleteDocumentRows(conn, tx, "dbo.Sessions", documentId);

                const string sql = "DELETE FROM dbo.Documents WHERE DocumentID = @DocumentID;";
                using var cmd = new SqlCommand(sql, conn, tx);
                cmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = documentId;
                var deleted = cmd.ExecuteNonQuery() > 0;
                tx.Commit();
                return deleted;
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }

        private static void DeleteDocumentRows(SqlConnection conn, SqlTransaction tx, string tableName, int documentId)
        {
            using var cmd = new SqlCommand($"DELETE FROM {tableName} WHERE DocumentID = @DocumentID;", conn, tx);
            cmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = documentId;
            cmd.ExecuteNonQuery();
        }

        private static Document ReadDocument(SqlDataReader reader)
        {
            return new Document(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetInt32(2),
                reader.GetDateTime(3),
                reader.GetBoolean(4))
            {
                Content = reader.GetString(5),
                Revision = reader.GetInt64(6)
            };
        }


        public EditOperation ApplyCollaborativeOperation(EditOperation operation)
        {
            ArgumentNullException.ThrowIfNull(operation);
            if (!DBConnection.IsDatabaseOnline())
                throw new InvalidOperationException("Cross-process collaborative editing requires the configured SQL Server database.");

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();
            using var tx = conn.BeginTransaction(IsolationLevel.Serializable);

            try
            {
                string currentContent;
                long currentRevision;
                const string documentSql = @"
                    SELECT Content, Revision
                    FROM dbo.Documents WITH (UPDLOCK, HOLDLOCK)
                    WHERE DocumentID = @DocumentID;";
                using (var documentCmd = new SqlCommand(documentSql, conn, tx))
                {
                    documentCmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = operation.DocumentID;
                    using var reader = documentCmd.ExecuteReader();
                    if (!reader.Read())
                        throw new DocumentNotFoundException(
                            operation.DocumentID,
                            $"Document {operation.DocumentID} does not exist.",
                            null!);
                    currentContent = reader.GetString(0);
                    currentRevision = reader.GetInt64(1);
                }

                var baseRevision = Math.Min(operation.BaseRevision, currentRevision);
                var transformed = operation;
                var lastHistoryRevision = baseRevision;
                const string historySql = @"
                    SELECT OperationID, DocumentID, SessionID, OpType, PositionIndex, Content, AppliedAt, BaseRevision, Revision
                    FROM dbo.EditOperations
                    WHERE DocumentID = @DocumentID AND Revision > @BaseRevision
                    ORDER BY Revision ASC;";
                using (var historyCmd = new SqlCommand(historySql, conn, tx))
                {
                    historyCmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = operation.DocumentID;
                    historyCmd.Parameters.Add("@BaseRevision", SqlDbType.BigInt).Value = baseRevision;
                    using var reader = historyCmd.ExecuteReader();
                    while (reader.Read())
                    {
                        var priorRevision = reader.GetInt64(8);
                        if (priorRevision != lastHistoryRevision + 1)
                            throw new DocumentRevisionConflictException(operation.DocumentID, currentRevision);
                        lastHistoryRevision = priorRevision;
                        EditOperation prior = reader.GetString(3).Equals("Delete", StringComparison.OrdinalIgnoreCase)
                            ? new DeleteOperation(reader.GetInt64(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(4), reader.GetString(5), reader.GetDateTime(6))
                            : new InsertOperation(reader.GetInt64(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(4), reader.GetString(5), reader.GetDateTime(6));
                        prior.BaseRevision = reader.GetInt64(7);
                        prior.Revision = reader.GetInt64(8);
                        transformed = transformed.TransformAgainst(prior);
                    }
                }
                if (lastHistoryRevision != currentRevision)
                    throw new DocumentRevisionConflictException(operation.DocumentID, currentRevision);

                var newRevision = currentRevision + 1;
                var updatedContent = transformed.ApplyTo(currentContent);
                const string updateSql = @"
                    UPDATE dbo.Documents
                    SET Content = @Content, Revision = @Revision
                    WHERE DocumentID = @DocumentID;";
                using (var updateCmd = new SqlCommand(updateSql, conn, tx))
                {
                    updateCmd.Parameters.Add("@Content", SqlDbType.NVarChar, -1).Value = updatedContent;
                    updateCmd.Parameters.Add("@Revision", SqlDbType.BigInt).Value = newRevision;
                    updateCmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = operation.DocumentID;
                    updateCmd.ExecuteNonQuery();
                }

                transformed.BaseRevision = baseRevision;
                transformed.Revision = newRevision;
                const string insertSql = @"
                    INSERT INTO dbo.EditOperations (DocumentID, SessionID, OpType, PositionIndex, Content, AppliedAt, BaseRevision, Revision)
                    VALUES (@DocumentID, @SessionID, @OpType, @PositionIndex, @Content, @AppliedAt, @BaseRevision, @Revision);
                    SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";
                using (var insertCmd = new SqlCommand(insertSql, conn, tx))
                {
                    insertCmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = transformed.DocumentID;
                    insertCmd.Parameters.Add("@SessionID", SqlDbType.Int).Value = transformed.SessionID;
                    insertCmd.Parameters.Add("@OpType", SqlDbType.NVarChar, 10).Value = transformed.OpType;
                    insertCmd.Parameters.Add("@PositionIndex", SqlDbType.Int).Value = transformed.PositionIndex;
                    insertCmd.Parameters.Add("@Content", SqlDbType.NVarChar, 500).Value = transformed.Content;
                    insertCmd.Parameters.Add("@AppliedAt", SqlDbType.DateTime2).Value = transformed.AppliedAt;
                    insertCmd.Parameters.Add("@BaseRevision", SqlDbType.BigInt).Value = transformed.BaseRevision;
                    insertCmd.Parameters.Add("@Revision", SqlDbType.BigInt).Value = transformed.Revision;
                    transformed.OperationID = (long)insertCmd.ExecuteScalar();
                }

                tx.Commit();
                return transformed;
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }
    }
}
