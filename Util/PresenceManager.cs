using System.Collections.Concurrent;

namespace CollabSpace.Util
{
    /// <summary>
    /// Holds live presence and cursor state for an active editor in a document session.
    /// </summary>
    public class EditorPresenceInfo
    {
        public int SessionID { get; set; }
        public int UserID { get; set; }
        public string UserName { get; set; } = string.Empty;
        public int DocumentID { get; set; }
        public int CursorPosition { get; set; }
        public string Status { get; set; } = "Active";
        public DateTime LastActiveAt { get; set; } = DateTime.UtcNow;

        public override string ToString()
        {
            return $"{UserName} (Session #{SessionID}, Cursor @ {CursorPosition}) [{Status}]";
        }
    }

    /// <summary>
    /// Thread-safe manager for tracking live editors and cursors across all documents.
    /// </summary>
    public class PresenceManager
    {
        private readonly ConcurrentDictionary<int, EditorPresenceInfo> _sessionPresence = new();

        public void RegisterSession(int sessionId, int documentId, int userId, string userName)
        {
            _sessionPresence[sessionId] = new EditorPresenceInfo
            {
                SessionID = sessionId,
                DocumentID = documentId,
                UserID = userId,
                UserName = userName,
                CursorPosition = 0,
                Status = "Active",
                LastActiveAt = DateTime.UtcNow
            };
        }

        public void UpdateCursor(int sessionId, int newPosition)
        {
            if (_sessionPresence.TryGetValue(sessionId, out var info))
            {
                info.CursorPosition = Math.Max(0, newPosition);
                info.LastActiveAt = DateTime.UtcNow;
            }
        }

        public void UpdateHeartbeat(int sessionId)
        {
            if (_sessionPresence.TryGetValue(sessionId, out var info))
            {
                info.LastActiveAt = DateTime.UtcNow;
            }
        }

        public void UpdateSessionStatus(int sessionId, string status)
        {
            if (_sessionPresence.TryGetValue(sessionId, out var info))
            {
                info.Status = status;
                info.LastActiveAt = DateTime.UtcNow;
            }
        }

        public void RemoveSession(int sessionId)
        {
            _sessionPresence.TryRemove(sessionId, out _);
        }

        public List<EditorPresenceInfo> GetActiveEditors(int documentId)
        {
            return _sessionPresence.Values
                .Where(p => p.DocumentID == documentId && p.Status == "Active")
                .OrderBy(p => p.UserName)
                .ToList();
        }

        public Dictionary<int, List<EditorPresenceInfo>> GetAllActivePresence()
        {
            return _sessionPresence.Values
                .Where(p => p.Status == "Active")
                .GroupBy(p => p.DocumentID)
                .ToDictionary(g => g.Key, g => g.ToList());
        }

        public int TotalActiveEditors => _sessionPresence.Values.Count(p => p.Status == "Active");
    }
}
