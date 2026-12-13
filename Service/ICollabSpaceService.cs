using CollabSpace.Entity;
using CollabSpace.Util;

namespace CollabSpace.Service
{
    /// <summary>
    /// Core service interface for CollabSpace platform.
    /// Exposes the 8 required domain methods and in-memory analytics.
    /// </summary>
    public interface ICollabSpaceService
    {
        // -------------------------------------------------------------
        // The 8 Core Required Methods (Sprint 3 / Section 4.2)
        // -------------------------------------------------------------

        /// <summary>
        /// Registers a new editing session for a document.
        /// Throws DocumentNotFoundException if documentId does not exist.
        /// </summary>
        Session OpenSession(int documentId, int userId);

        /// <summary>
        /// Ends an editing session explicitly (e.g. user closed tab/editor).
        /// </summary>
        bool CloseSession(int sessionId);

        /// <summary>
        /// Accepts an incoming edit operation from an active session.
        /// Throws SessionExpiredException if the session is expired or closed.
        /// </summary>
        EditOperation SubmitOperation(int sessionId, EditOperation op);

        /// <summary>
        /// Merges an operation into the shared document state, transforming it against concurrent operations.
        /// </summary>
        EditOperation MergeOperation(int documentId, EditOperation op);

        /// <summary>
        /// Returns the current merged document content.
        /// Throws DocumentNotFoundException if documentId does not exist.
        /// </summary>
        string GetDocumentSnapshot(int documentId);
        Document GetDocumentState(int documentId);
        long GetDocumentRevision(int documentId);

        /// <summary>
        /// Optionally locks a section for exclusive editing (e.g. a table or range).
        /// </summary>
        bool LockSection(int documentId, int startIndex, int endIndex, int sessionId);

        /// <summary>
        /// Releases an active section lock.
        /// </summary>
        bool UnlockSection(int documentId, int startIndex, int endIndex);

        /// <summary>
        /// Restores a document to a prior snapshot, recording restoration as a new version.
        /// </summary>
        bool RestoreVersion(int documentId, int snapshotId);
        bool RenameDocument(int documentId, int userId, string title);
        bool DeleteDocument(int documentId, int userId);
        string GetEditorName(int sessionId);

        // -------------------------------------------------------------
        // In-Memory Analytics (Section 4.3)
        // -------------------------------------------------------------
        List<Session> GetSessionsByStatus(IEnumerable<Session> sessions, string status);
        Dictionary<string, int> GetOperationCountByType(IEnumerable<EditOperation> ops);
        List<Session> GetStaleSessions(IEnumerable<Session> sessions, DateTime now, TimeSpan timeout);
        List<ActiveDocumentStat> GetMostActiveDocuments(IEnumerable<Document> docs, IEnumerable<EditOperation> ops, int topN);

        // -------------------------------------------------------------
        // Additional Operational & Presence Methods
        // -------------------------------------------------------------
        void Heartbeat(int sessionId);
        List<EditorPresenceInfo> GetLivePresence(int documentId);
        List<EditOperation> GetOperationsAfterRevision(int documentId, long revision);
        LatencyReport GetLatencyReport();
        long Subscribe(int documentId, int sessionId, Action<EditOperation> onOperationReceived, out string initialContent);
        void Unsubscribe(int documentId, int sessionId);
    }

    /// <summary>
    /// Immutable value object representing document activity stats.
    /// </summary>
    public record ActiveDocumentStat(int DocumentID, string Title, int OperationCount);
}
