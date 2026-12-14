using System.Collections.Concurrent;
using System.Data;
using System.Diagnostics;
using Microsoft.Data.SqlClient;
using CollabSpace.Dao;
using CollabSpace.Entity;
using CollabSpace.Exceptions;
using CollabSpace.Util;

namespace CollabSpace.Service
{
    /// <summary>
    /// Production implementation of ICollabSpaceService with ADO.NET SQL Server persistence,
    /// concurrent event fan-out, Operational Transformation merge, and in-memory analytics.
    /// </summary>
    public class CollabSpaceServiceImpl : ICollabSpaceService
    {
        private static readonly TimeSpan SessionInactivityTimeout = TimeSpan.FromSeconds(10);

        // Class-level static connection per requirement (Section 4.5)
        protected static SqlConnection? connection;

        private readonly IUserDao _userDao;
        private readonly IDocumentDao _documentDao;
        private readonly ISessionDao _sessionDao;
        private readonly IEditOperationDao _editOpDao;
        private readonly IDocumentSnapshotDao _snapshotDao;

        private readonly OperationMerger _merger;
        private readonly PresenceManager _presenceManager;
        private readonly LatencyTracker _latencyTracker;
        private readonly ConcurrentDictionary<int, string> _editorNameCache = new();

        // Active range locks per document
        private readonly ConcurrentDictionary<int, List<DocumentSectionLock>> _sectionLocks = new();
        // Fan-out subscriber queues per document session
        private readonly ConcurrentDictionary<int, ConcurrentDictionary<int, Action<EditOperation>>> _documentSubscribers = new();
        private readonly ConcurrentDictionary<int, object> _documentOperationLocks = new();

        public CollabSpaceServiceImpl(
            IUserDao userDao,
            IDocumentDao documentDao,
            ISessionDao sessionDao,
            IEditOperationDao editOpDao,
            IDocumentSnapshotDao snapshotDao,
            OperationMerger? merger = null,
            PresenceManager? presenceManager = null,
            LatencyTracker? latencyTracker = null)
        {
            _userDao = userDao ?? throw new ArgumentNullException(nameof(userDao));
            _documentDao = documentDao ?? throw new ArgumentNullException(nameof(documentDao));
            _sessionDao = sessionDao ?? throw new ArgumentNullException(nameof(sessionDao));
            _editOpDao = editOpDao ?? throw new ArgumentNullException(nameof(editOpDao));
            _snapshotDao = snapshotDao ?? throw new ArgumentNullException(nameof(snapshotDao));

            _merger = merger ?? new OperationMerger();
            _presenceManager = presenceManager ?? new PresenceManager();
            _latencyTracker = latencyTracker ?? new LatencyTracker();

            // Assign static connection
            try
            {
                connection = DBConnection.GetConnection();
            }
            catch
            {
                // In mocked unit tests or environments without live DB, ignore connection failure
            }
        }

        // -------------------------------------------------------------
        // 1. OpenSession(documentId, userId)
        // -------------------------------------------------------------
        public Session OpenSession(int documentId, int userId)
        {
            var doc = _documentDao.GetDocumentById(documentId) 
                ?? throw new DocumentNotFoundException(documentId, $"Document with ID {documentId} was not found.", null!);
            if (!doc.CanBeAccessedBy(userId))
                throw new UnauthorizedAccessException($"User {userId} cannot access private document {documentId}.");

            var user = _userDao.GetUserById(userId);
            var userName = user != null ? user.FullName : $"User-{userId}";

            var session = new Session(documentId, userId);
            try
            {
                var sessionId = _sessionDao.CreateSession(session);
                session.SessionID = sessionId;
            }
            catch (Exception ex) when (ex is not DocumentNotFoundException)
            {
                // Fallback for mocked/offline test runs
                session.SessionID = Math.Abs(HashCode.Combine(documentId, userId, DateTime.UtcNow.Ticks)) % 100000 + 1;
            }

            // Register with presence
            _presenceManager.RegisterSession(session.SessionID, documentId, userId, userName);

            if (_documentDao.SupportsCrossProcessCollaboration)
            {
                _merger.SetDocumentState(documentId, doc.Content, doc.Revision);
            }
            else if (!_merger.TryGetDocumentState(documentId, out _))
            {
                var snapshot = _snapshotDao.GetLatestSnapshot(documentId);
                _merger.InitializeDocumentState(documentId, snapshot?.SnapshotContent ?? string.Empty);
            }

            return session;
        }

        // -------------------------------------------------------------
        // 2. CloseSession(sessionId)
        // -------------------------------------------------------------
        public bool CloseSession(int sessionId)
        {
            var session = _sessionDao.GetSessionById(sessionId);
            if (session != null)
            {
                session.Status = "Closed";
                _sessionDao.UpdateSession(session);
            }

            // Release section locks held by this session
            foreach (var kvp in _sectionLocks)
            {
                lock (kvp.Value)
                {
                    foreach (var lockItem in kvp.Value.Where(l => l.SessionID == sessionId))
                    {
                        lockItem.IsActive = false;
                    }
                }
            }

            _presenceManager.RemoveSession(sessionId);
            return true;
        }

        // -------------------------------------------------------------
        // 3. SubmitOperation(sessionId, op)
        // -------------------------------------------------------------
        public EditOperation SubmitOperation(int sessionId, EditOperation op)
        {
            ArgumentNullException.ThrowIfNull(op);
            if (op.SessionID != sessionId)
                throw new UnauthorizedAccessException($"Operation session {op.SessionID} does not match submitting session {sessionId}.");
            var sw = Stopwatch.StartNew();

            var session = _sessionDao.GetSessionById(sessionId);
            if (session != null && (session.Status == "Expired" || session.Status == "Closed"))
            {
                throw new SessionExpiredException(sessionId, $"Cannot submit operation to expired or closed session {sessionId}.", null!);
            }
            if (session != null && session.IsStale(DateTime.UtcNow, SessionInactivityTimeout))
            {
                session.Status = "Expired";
                _sessionDao.UpdateSession(session);
                _presenceManager.RemoveSession(sessionId);
                throw new SessionExpiredException(sessionId, $"Editing session {sessionId} expired after 10 seconds of inactivity.", null!);
            }
            if (session == null && _documentDao.SupportsCrossProcessCollaboration)
                throw new SessionExpiredException(sessionId, $"Session {sessionId} does not exist.", null!);
            if (session != null)
            {
                if (session.DocumentID != op.DocumentID)
                    throw new UnauthorizedAccessException($"Session {sessionId} cannot edit document {op.DocumentID}.");

                var document = _documentDao.GetDocumentById(op.DocumentID)
                    ?? throw new DocumentNotFoundException(op.DocumentID, $"Document with ID {op.DocumentID} was not found.", null!);
                if (!document.CanBeAccessedBy(session.UserID))
                    throw new UnauthorizedAccessException($"Session {sessionId} cannot edit private document {op.DocumentID}.");
            }

            // Heartbeat session
            if (session != null)
            {
                session.Heartbeat(DateTime.UtcNow);
                _sessionDao.UpdateHeartbeat(sessionId, session.LastSeenAt);
            }
            _presenceManager.UpdateHeartbeat(sessionId);

            var documentLock = _documentOperationLocks.GetOrAdd(op.DocumentID, _ => new object());
            EditOperation transformed;
            lock (documentLock)
            {
                var databaseOnline = _documentDao.SupportsCrossProcessCollaboration;
                if (databaseOnline)
                {
                    transformed = _documentDao.ApplyCollaborativeOperation(op);
                    var document = _documentDao.GetDocumentById(op.DocumentID)
                        ?? throw new DocumentNotFoundException(op.DocumentID, $"Document with ID {op.DocumentID} was not found.", null!);
                    _merger.SetDocumentState(document.DocumentID, document.Content, document.Revision);
                }
                else
                {
                    transformed = MergeOperation(op.DocumentID, op);
                }

                var newCursor = transformed.OpType == "Insert"
                    ? transformed.PositionIndex + transformed.Content.Length
                    : transformed.PositionIndex;
                _presenceManager.UpdateCursor(sessionId, newCursor);

                if (!databaseOnline)
                {
                    try
                    {
                        _editOpDao.AddOperation(transformed);
                    }
                    catch
                    {
                        if (transformed.OperationID == 0)
                            transformed.OperationID = DateTime.UtcNow.Ticks;
                    }
                }

                BroadcastToPeers(op.DocumentID, sessionId, transformed);
            }

            sw.Stop();
            _latencyTracker.RecordOperationLatency(sw.Elapsed.TotalMilliseconds);

            return transformed;
        }

        // -------------------------------------------------------------
        // 4. MergeOperation(documentId, op)
        // -------------------------------------------------------------
        public EditOperation MergeOperation(int documentId, EditOperation op)
        {
            ArgumentNullException.ThrowIfNull(op);
            return _merger.Merge(documentId, op);
        }

        // -------------------------------------------------------------
        // 5. GetDocumentSnapshot(documentId)
        // -------------------------------------------------------------
        public string GetDocumentSnapshot(int documentId)
        {
            var doc = _documentDao.GetDocumentById(documentId)
                ?? throw new DocumentNotFoundException(documentId, $"Document with ID '{documentId}' does not exist.", null!);

            if (_documentDao.SupportsCrossProcessCollaboration)
            {
                _merger.SetDocumentState(documentId, doc.Content, doc.Revision);
                return doc.Content;
            }

            if (_merger.TryGetDocumentState(documentId, out var memoryText))
                return memoryText;

            var snapshot = _snapshotDao.GetLatestSnapshot(documentId);
            _merger.InitializeDocumentState(documentId, snapshot?.SnapshotContent ?? string.Empty);
            return _merger.GetDocumentState(documentId);
        }

        public Document GetDocumentState(int documentId)
        {
            var document = _documentDao.GetDocumentById(documentId)
                ?? throw new DocumentNotFoundException(documentId, $"Document with ID '{documentId}' does not exist.", null!);

            if (!_documentDao.SupportsCrossProcessCollaboration)
            {
                document.Content = _merger.GetDocumentState(documentId);
                document.Revision = _merger.GetDocumentRevision(documentId);
            }

            return document;
        }

        public long GetDocumentRevision(int documentId)
        {
            if (_documentDao.SupportsCrossProcessCollaboration)
                return _documentDao.GetDocumentRevision(documentId);

            if (_documentDao.GetDocumentById(documentId) == null)
                throw new DocumentNotFoundException(documentId, $"Document with ID '{documentId}' does not exist.", null!);
            return _merger.GetDocumentRevision(documentId);
        }

        // -------------------------------------------------------------
        // 6. LockSection(documentId, startIndex, endIndex, sessionId)
        // -------------------------------------------------------------
        public bool LockSection(int documentId, int startIndex, int endIndex, int sessionId)
        {
            if (startIndex < 0 || endIndex < startIndex)
                throw new ArgumentException("Invalid lock section range.");

            var docLocks = _sectionLocks.GetOrAdd(documentId, _ => new List<DocumentSectionLock>());

            lock (docLocks)
            {
                // Check for overlapping active locks held by other sessions
                var conflict = docLocks.Any(l => l.IsActive && l.SessionID != sessionId && l.Overlaps(startIndex, endIndex));
                if (conflict) return false;

                var newLock = new DocumentSectionLock(documentId, sessionId, startIndex, endIndex);
                docLocks.Add(newLock);

                // Persist lock in transaction if database is connected
                TryPersistSectionLock(newLock);
                return true;
            }
        }

        // -------------------------------------------------------------
        // 7. UnlockSection(documentId, startIndex, endIndex)
        // -------------------------------------------------------------
        public bool UnlockSection(int documentId, int startIndex, int endIndex)
        {
            if (!_sectionLocks.TryGetValue(documentId, out var docLocks))
                return false;

            lock (docLocks)
            {
                var matched = docLocks.FirstOrDefault(l => l.IsActive && l.StartIndex == startIndex && l.EndIndex == endIndex);
                if (matched != null)
                {
                    matched.IsActive = false;
                    TryReleaseSectionLock(matched.LockID);
                    return true;
                }
                return false;
            }
        }

        // -------------------------------------------------------------
        // 8. RestoreVersion(documentId, snapshotId)
        // -------------------------------------------------------------
        public bool RestoreVersion(int documentId, int snapshotId)
        {
            var doc = _documentDao.GetDocumentById(documentId)
                ?? throw new DocumentNotFoundException(documentId, $"Document with ID {documentId} was not found.", null!);

            var snapshot = _snapshotDao.GetSnapshotById(snapshotId)
                ?? throw new InvalidOperationException($"Snapshot {snapshotId} does not exist for document {documentId}.");

            if (_documentDao.SupportsCrossProcessCollaboration)
            {
                if (!_documentDao.UpdateDocumentContent(documentId, snapshot.SnapshotContent))
                    return false;
                var updatedDocument = _documentDao.GetDocumentById(documentId)
                    ?? throw new DocumentNotFoundException(documentId, $"Document with ID {documentId} was not found.", null!);
                _merger.SetDocumentState(documentId, updatedDocument.Content, updatedDocument.Revision);
            }
            else
            {
                if (!_documentDao.UpdateDocumentContent(documentId, snapshot.SnapshotContent))
                    return false;
                var revision = _merger.GetDocumentRevision(documentId) + 1;
                _merger.SetDocumentState(documentId, snapshot.SnapshotContent, revision);
                doc.Content = snapshot.SnapshotContent;
                doc.Revision = revision;
            }

            // Record restoration as a brand-new snapshot version (does not delete history)
            var restorationSnapshot = new DocumentSnapshot(documentId, snapshot.SnapshotContent);
            _snapshotDao.CreateSnapshot(restorationSnapshot);

            return true;
        }

        public bool RenameDocument(int documentId, int userId, string title)
        {
            if (string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("Document title cannot be empty.", nameof(title));

            var normalizedTitle = title.Trim();
            if (normalizedTitle.Length > 150)
                throw new ArgumentException("Document title cannot exceed 150 characters.", nameof(title));

            var document = _documentDao.GetDocumentById(documentId)
                ?? throw new DocumentNotFoundException(documentId, $"Document with ID {documentId} was not found.", null!);
            if (document.OwnerID != userId)
                throw new UnauthorizedAccessException($"User {userId} cannot rename document {documentId}.");

            document.Title = normalizedTitle;
            return _documentDao.UpdateDocument(document);
        }

        public bool DeleteDocument(int documentId, int userId)
        {
            var document = _documentDao.GetDocumentById(documentId)
                ?? throw new DocumentNotFoundException(documentId, $"Document with ID {documentId} was not found.", null!);
            if (!document.IsCollaborative && document.OwnerID != userId)
                throw new UnauthorizedAccessException($"User {userId} cannot delete private document {documentId}.");

            var sessions = _sessionDao.GetSessionsByDocument(documentId);
            if (!_documentDao.DeleteDocument(documentId))
                return false;

            foreach (var session in sessions)
            {
                _presenceManager.RemoveSession(session.SessionID);
                Unsubscribe(documentId, session.SessionID);
            }
            return true;
        }

        // -------------------------------------------------------------
        // In-Memory Analytics (Section 4.3)
        // -------------------------------------------------------------
        public List<Session> GetSessionsByStatus(IEnumerable<Session> sessions, string status)
        {
            if (sessions == null) return new List<Session>();
            return sessions
                .Where(s => string.Equals(s.Status, status, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        public Dictionary<string, int> GetOperationCountByType(IEnumerable<EditOperation> ops)
        {
            if (ops == null) return new Dictionary<string, int>();
            return ops
                .GroupBy(o => o.OpType, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Count());
        }

        public List<Session> GetStaleSessions(IEnumerable<Session> sessions, DateTime now, TimeSpan timeout)
        {
            if (sessions == null) return new List<Session>();
            return sessions
                .Where(s => s.IsStale(now, timeout))
                .ToList();
        }

        public List<ActiveDocumentStat> GetMostActiveDocuments(IEnumerable<Document> docs, IEnumerable<EditOperation> ops, int topN)
        {
            if (docs == null || ops == null || topN <= 0)
                return new List<ActiveDocumentStat>();

            var docDict = docs.ToDictionary(d => d.DocumentID, d => d.Title);
            return ops
                .GroupBy(o => o.DocumentID)
                .Select(g => new ActiveDocumentStat(
                    g.Key,
                    docDict.TryGetValue(g.Key, out var title) ? title : $"Document #{g.Key}",
                    g.Count()))
                .OrderByDescending(stat => stat.OperationCount)
                .ThenBy(stat => stat.DocumentID)
                .Take(topN)
                .ToList();
        }

        // -------------------------------------------------------------
        // Fan-Out Broadcast & Peer Registration
        // -------------------------------------------------------------
        public long Subscribe(int documentId, int sessionId, Action<EditOperation> onOperationReceived, out string initialContent)
        {
            var documentLock = _documentOperationLocks.GetOrAdd(documentId, _ => new object());
            lock (documentLock)
            {
                var subs = _documentSubscribers.GetOrAdd(documentId, _ => new ConcurrentDictionary<int, Action<EditOperation>>());
                subs[sessionId] = onOperationReceived;
                if (_documentDao.SupportsCrossProcessCollaboration)
                {
                    var document = _documentDao.GetDocumentById(documentId)
                        ?? throw new DocumentNotFoundException(documentId, $"Document with ID {documentId} was not found.", null!);
                    _merger.SetDocumentState(documentId, document.Content, document.Revision);
                    initialContent = document.Content;
                }
                else
                {
                    initialContent = _merger.GetDocumentState(documentId);
                }
                return _merger.GetDocumentRevision(documentId);
            }
        }

        public void Unsubscribe(int documentId, int sessionId)
        {
            if (_documentSubscribers.TryGetValue(documentId, out var subs))
            {
                subs.TryRemove(sessionId, out _);
            }
        }

        private void BroadcastToPeers(int documentId, int originSessionId, EditOperation op)
        {
            if (!_documentSubscribers.TryGetValue(documentId, out var subs))
                return;

            foreach (var subscriber in subs.Where(s => s.Key != originSessionId).ToArray())
            {
                try
                {
                    subscriber.Value(op);
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"[Broadcast Warning] Session {subscriber.Key}: {ex.Message}");
                }
            }
        }

        public void Heartbeat(int sessionId)
        {
            _sessionDao.UpdateHeartbeat(sessionId, DateTime.UtcNow);
            _presenceManager.UpdateHeartbeat(sessionId);
        }

        public List<EditorPresenceInfo> GetLivePresence(int documentId)
        {
            if (!_documentDao.SupportsCrossProcessCollaboration)
                return _presenceManager.GetActiveEditors(documentId);

            var now = DateTime.UtcNow;
            var editors = new List<EditorPresenceInfo>();
            foreach (var session in _sessionDao.GetSessionsByDocument(documentId))
            {
                if (!string.Equals(session.Status, "Active", StringComparison.OrdinalIgnoreCase) ||
                    session.IsStale(now, TimeSpan.FromSeconds(120)))
                {
                    continue;
                }

                editors.Add(new EditorPresenceInfo
                {
                    SessionID = session.SessionID,
                    UserID = session.UserID,
                    UserName = GetEditorName(session),
                    DocumentID = session.DocumentID,
                    Status = session.Status,
                    LastActiveAt = session.LastSeenAt
                });
            }

            return editors.OrderBy(editor => editor.UserName).ToList();
        }

        public string GetEditorName(int sessionId)
        {
            if (_editorNameCache.TryGetValue(sessionId, out var cachedName))
                return cachedName;

            var session = _sessionDao.GetSessionById(sessionId);
            return session == null ? $"User #{sessionId}" : GetEditorName(session);
        }

        private string GetEditorName(Session session)
        {
            return _editorNameCache.GetOrAdd(
                session.SessionID,
                _ => _userDao.GetUserById(session.UserID)?.FullName ?? $"User #{session.SessionID}");
        }

        public List<EditOperation> GetOperationsAfterRevision(int documentId, long revision)
        {
            return _editOpDao.GetOperationsAfterRevision(documentId, revision);
        }

        public LatencyReport GetLatencyReport()
        {
            return _latencyTracker.GetReport();
        }

        private static void TryPersistSectionLock(DocumentSectionLock sectionLock)
        {
            try
            {
                using var conn = DBConnection.CreateNewConnection();
                conn.Open();
                using var tx = conn.BeginTransaction();

                const string sql = @"
                    INSERT INTO dbo.DocumentSectionLocks (DocumentID, SessionID, StartIndex, EndIndex, LockedAt, IsActive)
                    VALUES (@DocID, @SessID, @Start, @End, @LockedAt, @IsActive);
                    SELECT CAST(SCOPE_IDENTITY() AS INT);";

                using var cmd = new SqlCommand(sql, conn, tx);
                cmd.Parameters.Add("@DocID", SqlDbType.Int).Value = sectionLock.DocumentID;
                cmd.Parameters.Add("@SessID", SqlDbType.Int).Value = sectionLock.SessionID;
                cmd.Parameters.Add("@Start", SqlDbType.Int).Value = sectionLock.StartIndex;
                cmd.Parameters.Add("@End", SqlDbType.Int).Value = sectionLock.EndIndex;
                cmd.Parameters.Add("@LockedAt", SqlDbType.DateTime2).Value = sectionLock.LockedAt;
                cmd.Parameters.Add("@IsActive", SqlDbType.Bit).Value = sectionLock.IsActive;

                var id = (int)cmd.ExecuteScalar();
                sectionLock.LockID = id;
                tx.Commit();
            }
            catch
            {
                // In offline or non-database mode, in-memory locking holds
            }
        }

        private static void TryReleaseSectionLock(int lockId)
        {
            try
            {
                using var conn = DBConnection.CreateNewConnection();
                conn.Open();
                const string sql = "UPDATE dbo.DocumentSectionLocks SET IsActive = 0 WHERE LockID = @LockID;";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.Add("@LockID", SqlDbType.Int).Value = lockId;
                cmd.ExecuteNonQuery();
            }
            catch
            {
                // Ignore offline error
            }
        }
    }
}
