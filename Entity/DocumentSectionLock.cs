namespace CollabSpace.Entity
{
    /// <summary>
    /// Represents an exclusive range lock on a document section held by a session.
    /// </summary>
    public class DocumentSectionLock
    {
        private int _lockId;
        private int _documentId;
        private int _sessionId;
        private int _startIndex;
        private int _endIndex;
        private DateTime _lockedAt;
        private bool _isActive;

        public int LockID
        {
            get => _lockId;
            set => _lockId = value;
        }

        public int DocumentID
        {
            get => _documentId;
            set => _documentId = value;
        }

        public int SessionID
        {
            get => _sessionId;
            set => _sessionId = value;
        }

        public int StartIndex
        {
            get => _startIndex;
            set
            {
                if (value < 0)
                    throw new ArgumentException("StartIndex cannot be negative.", nameof(value));
                _startIndex = value;
            }
        }

        public int EndIndex
        {
            get => _endIndex;
            set
            {
                if (value < _startIndex)
                    throw new ArgumentException("EndIndex cannot be less than StartIndex.", nameof(value));
                _endIndex = value;
            }
        }

        public DateTime LockedAt
        {
            get => _lockedAt;
            set => _lockedAt = value;
        }

        public bool IsActive
        {
            get => _isActive;
            set => _isActive = value;
        }

        public DocumentSectionLock()
        {
            _lockedAt = DateTime.UtcNow;
            _isActive = true;
        }

        public DocumentSectionLock(int lockId, int documentId, int sessionId, int startIndex, int endIndex, DateTime lockedAt, bool isActive)
        {
            LockID = lockId;
            DocumentID = documentId;
            SessionID = sessionId;
            StartIndex = startIndex;
            EndIndex = endIndex;
            LockedAt = lockedAt;
            IsActive = isActive;
        }

        public DocumentSectionLock(int documentId, int sessionId, int startIndex, int endIndex)
            : this(0, documentId, sessionId, startIndex, endIndex, DateTime.UtcNow, true)
        {
        }

        public bool Overlaps(int start, int end)
        {
            return IsActive && !(end < StartIndex || start > EndIndex);
        }

        public override string ToString()
        {
            return $"SectionLock [ID={LockID}, Doc={DocumentID}, Sess={SessionID}, Range=[{StartIndex}-{EndIndex}], Active={IsActive}]";
        }
    }
}
