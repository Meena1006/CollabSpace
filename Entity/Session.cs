namespace CollabSpace.Entity
{
    /// <summary>
    /// Represents an active or closed editing session between a user and a document.
    /// </summary>
    public class Session
    {
        private int _sessionId;
        private int _documentId;
        private int _userId;
        private DateTime _connectedAt;
        private DateTime _lastSeenAt;
        private string _status = "Active";

        private static readonly HashSet<string> AllowedStatuses = new(StringComparer.OrdinalIgnoreCase)
        {
            "Active", "Closed", "Expired", "Idle"
        };

        public int SessionID
        {
            get => _sessionId;
            set
            {
                if (value < 0)
                    throw new ArgumentException("SessionID cannot be negative.", nameof(value));
                _sessionId = value;
            }
        }

        public int DocumentID
        {
            get => _documentId;
            set
            {
                if (value <= 0)
                    throw new ArgumentException("DocumentID must be positive.", nameof(value));
                _documentId = value;
            }
        }

        public int UserID
        {
            get => _userId;
            set
            {
                if (value <= 0)
                    throw new ArgumentException("UserID must be positive.", nameof(value));
                _userId = value;
            }
        }

        public DateTime ConnectedAt
        {
            get => _connectedAt;
            set => _connectedAt = value;
        }

        public DateTime LastSeenAt
        {
            get => _lastSeenAt;
            set
            {
                if (value < _connectedAt)
                    throw new ArgumentException("LastSeenAt cannot be earlier than ConnectedAt.", nameof(value));
                _lastSeenAt = value;
            }
        }

        public string Status
        {
            get => _status;
            set
            {
                if (string.IsNullOrWhiteSpace(value) || !AllowedStatuses.Contains(value.Trim()))
                    throw new ArgumentException($"Invalid session status: '{value}'. Allowed: Active, Closed, Expired, Idle.", nameof(value));
                _status = char.ToUpperInvariant(value[0]) + value[1..].ToLowerInvariant();
            }
        }

        public Session()
        {
            var now = DateTime.UtcNow;
            _connectedAt = now;
            _lastSeenAt = now;
            _status = "Active";
        }

        public Session(int sessionId, int documentId, int userId, DateTime connectedAt, DateTime lastSeenAt, string status)
        {
            SessionID = sessionId;
            DocumentID = documentId;
            UserID = userId;
            ConnectedAt = connectedAt;
            LastSeenAt = lastSeenAt;
            Status = status;
        }

        public Session(int documentId, int userId)
            : this(0, documentId, userId, DateTime.UtcNow, DateTime.UtcNow, "Active")
        {
        }


        //A heartbeat is a periodic signal or activity update used to indicate that a session or 
        // connection is still active.

        public void Heartbeat(DateTime seenAt)
        {
            if (Status == "Closed" || Status == "Expired")
                throw new InvalidOperationException($"Cannot record heartbeat for session in '{Status}' status.");
            LastSeenAt = seenAt;
        }

        public bool IsStale(DateTime now, TimeSpan timeout)
        {
            return Status == "Active" && (now - LastSeenAt) >= timeout;
        }

        public override string ToString()
        {
            return $"Session [ID={SessionID}, DocID={DocumentID}, UserID={UserID}, Status={Status}, LastSeen={LastSeenAt:yyyy-MM-dd HH:mm:ss}]";
        }
    }
}
