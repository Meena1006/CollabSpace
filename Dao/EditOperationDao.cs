using System.Collections.Concurrent;
using System.Data;
using System.Text;
using Microsoft.Data.SqlClient;
using CollabSpace.Entity;
using CollabSpace.Util;

namespace CollabSpace.Dao
{
    public class EditOperationDao : IEditOperationDao
    {
        //unordered collection that allows multiple threads to add and retrieve items safely.
        private static readonly ConcurrentBag<EditOperation> _inMemoryStore = new();
        private static long _nextId = 1;

        public long AddOperation(EditOperation op)
        {
            ArgumentNullException.ThrowIfNull(op);

            if (!DBConnection.IsDatabaseOnline())
            {
                var id = Interlocked.Increment(ref _nextId);
                op.OperationID = id;
                _inMemoryStore.Add(op);
                return id;
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = @"
                INSERT INTO dbo.EditOperations (DocumentID, SessionID, OpType, PositionIndex, Content, AppliedAt, BaseRevision, Revision)
                VALUES (@DocumentID, @SessionID, @OpType, @PositionIndex, @Content, @AppliedAt, @BaseRevision, @Revision);
                SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = op.DocumentID;
            cmd.Parameters.Add("@SessionID", SqlDbType.Int).Value = op.SessionID;
            cmd.Parameters.Add("@OpType", SqlDbType.NVarChar, 10).Value = op.OpType;
            cmd.Parameters.Add("@PositionIndex", SqlDbType.Int).Value = op.PositionIndex;
            cmd.Parameters.Add("@Content", SqlDbType.NVarChar, 500).Value = op.Content;
            cmd.Parameters.Add("@AppliedAt", SqlDbType.DateTime2).Value = op.AppliedAt;
            cmd.Parameters.Add("@BaseRevision", SqlDbType.BigInt).Value = op.BaseRevision;
            cmd.Parameters.Add("@Revision", SqlDbType.BigInt).Value = op.Revision;

            var newId = (long)cmd.ExecuteScalar();
            op.OperationID = newId;
            return newId;
        }

        public int AddOperationsBatch(IEnumerable<EditOperation> ops)
        {
            var opList = ops?.ToList();
            if (opList == null || opList.Count == 0) return 0;

            if (!DBConnection.IsDatabaseOnline())
            {
                foreach (var op in opList)
                {
                    op.OperationID = Interlocked.Increment(ref _nextId);
                    _inMemoryStore.Add(op);
                }
                return opList.Count;
            }

            using var conn = DBConnection.CreateNewConnection();
            conn.Open();
            using var tx = conn.BeginTransaction();

            try
            {
                var totalInserted = 0;
                var chunks = opList.Chunk(50); // Split the operations into chunks of 50 for batch insertion

                foreach (var chunk in chunks)
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("INSERT INTO dbo.EditOperations (DocumentID, SessionID, OpType, PositionIndex, Content, AppliedAt, BaseRevision, Revision) VALUES ");
                    using var cmd = new SqlCommand { Connection = conn, Transaction = tx };

                    var idx = 0;
                    foreach (var op in chunk)
                    {
                        if (idx > 0) sb.Append(", ");
                        sb.AppendLine($"(@Doc{idx}, @Sess{idx}, @Type{idx}, @Pos{idx}, @Content{idx}, @Applied{idx}, @Base{idx}, @Revision{idx})");

                        cmd.Parameters.Add($"@Doc{idx}", SqlDbType.Int).Value = op.DocumentID;
                        cmd.Parameters.Add($"@Sess{idx}", SqlDbType.Int).Value = op.SessionID;
                        cmd.Parameters.Add($"@Type{idx}", SqlDbType.NVarChar, 10).Value = op.OpType;
                        cmd.Parameters.Add($"@Pos{idx}", SqlDbType.Int).Value = op.PositionIndex;
                        cmd.Parameters.Add($"@Content{idx}", SqlDbType.NVarChar, 500).Value = op.Content;
                        cmd.Parameters.Add($"@Applied{idx}", SqlDbType.DateTime2).Value = op.AppliedAt;
                        cmd.Parameters.Add($"@Base{idx}", SqlDbType.BigInt).Value = op.BaseRevision;
                        cmd.Parameters.Add($"@Revision{idx}", SqlDbType.BigInt).Value = op.Revision;
                        idx++;
                    }

                    cmd.CommandText = sb.ToString();
                    totalInserted += cmd.ExecuteNonQuery();
                }

                tx.Commit();
                return totalInserted;
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }

        public List<EditOperation> GetOperationsByDocument(int documentId)
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                return _inMemoryStore
                    .Where(o => o.DocumentID == documentId)
                    .OrderBy(o => o.Revision)
                    .ThenBy(o => o.OperationID)
                    .ToList();
            }

            var ops = new List<EditOperation>();
            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = @"
                SELECT OperationID, DocumentID, SessionID, OpType, PositionIndex, Content, AppliedAt, BaseRevision, Revision
                FROM dbo.EditOperations
                WHERE DocumentID = @DocumentID
                ORDER BY Revision ASC, OperationID ASC;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = documentId;
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                ops.Add(ReadOperation(reader));
            }
            return ops;
        }

        public List<EditOperation> GetOperationsAfterRevision(int documentId, long revision)
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                return _inMemoryStore
                    .Where(op => op.DocumentID == documentId && op.Revision > revision)
                    .OrderBy(op => op.Revision)
                    .ThenBy(op => op.OperationID)
                    .ToList();
            }

            var operations = new List<EditOperation>();
            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = @"
                SELECT OperationID, DocumentID, SessionID, OpType, PositionIndex, Content, AppliedAt, BaseRevision, Revision
                FROM dbo.EditOperations
                WHERE DocumentID = @DocumentID AND Revision > @Revision
                ORDER BY Revision ASC;";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@DocumentID", SqlDbType.Int).Value = documentId;
            cmd.Parameters.Add("@Revision", SqlDbType.BigInt).Value = revision;

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                operations.Add(ReadOperation(reader));

            return operations;
        }

        public List<EditOperation> GetAllOperations()
        {
            if (!DBConnection.IsDatabaseOnline())
            {
                return _inMemoryStore
                    .OrderBy(o => o.Revision)
                    .ThenBy(o => o.OperationID)
                    .ToList();
            }

            var ops = new List<EditOperation>();
            using var conn = DBConnection.CreateNewConnection();
            conn.Open();

            const string sql = @"
                SELECT OperationID, DocumentID, SessionID, OpType, PositionIndex, Content, AppliedAt, BaseRevision, Revision
                FROM dbo.EditOperations
                ORDER BY Revision ASC, OperationID ASC;";

            using var cmd = new SqlCommand(sql, conn);
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                ops.Add(ReadOperation(reader));
            }
            return ops;
        }

        private static EditOperation ReadOperation(SqlDataReader reader)
        {
            EditOperation operation = reader.GetString(3).Equals("Delete", StringComparison.OrdinalIgnoreCase)
                ? new DeleteOperation(reader.GetInt64(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(4), reader.GetString(5), reader.GetDateTime(6))
                : new InsertOperation(reader.GetInt64(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(4), reader.GetString(5), reader.GetDateTime(6));
            operation.BaseRevision = reader.GetInt64(7);
            operation.Revision = reader.GetInt64(8);
            return operation;
        }
    }
}
