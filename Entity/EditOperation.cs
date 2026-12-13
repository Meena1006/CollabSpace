namespace CollabSpace.Entity
{
    /// <summary>
    /// Abstract base class for all granular document mutations (Operational Transformation unit).
    /// </summary>
    public abstract class EditOperation
    {
        private long _operationId;
        private int _documentId;
        private int _sessionId;
        private string _opType = string.Empty;
        private int _positionIndex;
        private string _content = string.Empty;
        private DateTime _appliedAt;
        private long _baseRevision;
        private long _revision;

        public long OperationID
        {
            get => _operationId;
            set
            {
                if (value < 0)
                    throw new ArgumentException("OperationID cannot be negative.", nameof(value));
                _operationId = value;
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

        public int SessionID
        {
            get => _sessionId;
            set
            {
                if (value <= 0)
                    throw new ArgumentException("SessionID must be positive.", nameof(value));
                _sessionId = value;
            }
        }

        public string OpType
        {
            get => _opType;
            protected set
            {
                if (string.IsNullOrWhiteSpace(value))
                    throw new ArgumentException("OpType cannot be empty.", nameof(value));
                _opType = value.Trim();
            }
        }

        public int PositionIndex
        {
            get => _positionIndex;
            set
            {
                if (value < 0)
                    throw new ArgumentException("PositionIndex cannot be negative.", nameof(value));
                _positionIndex = value;
            }
        }

        public string Content
        {
            get => _content;
            set => _content = value ?? string.Empty;
        }

        public DateTime AppliedAt
        {
            get => _appliedAt;
            set => _appliedAt = value;
        }

        public long BaseRevision
        {
            get => _baseRevision;
            set
            {
                if (value < 0)
                    throw new ArgumentException("BaseRevision cannot be negative.", nameof(value));
                _baseRevision = value;
            }
        }

        public long Revision
        {
            get => _revision;
            set
            {
                if (value < 0)
                    throw new ArgumentException("Revision cannot be negative.", nameof(value));
                _revision = value;
            }
        }

        protected EditOperation()
        {
            _appliedAt = DateTime.UtcNow;
        }

        protected EditOperation(long operationId, int documentId, int sessionId, string opType, int positionIndex, string content, DateTime appliedAt)
        {
            OperationID = operationId;
            DocumentID = documentId;
            SessionID = sessionId;
            OpType = opType;
            PositionIndex = positionIndex;
            Content = content;
            AppliedAt = appliedAt;
        }

        /// <summary>
        /// Polymorphic mutation application: mutates text in-memory.
        /// </summary>
        public abstract string ApplyTo(string currentText);

        /// <summary>
        /// Operational Transformation (OT): Transforms this operation against another concurrent operation.
        /// Returns a new transformed operation to preserve convergence.
        /// </summary>
        public abstract EditOperation TransformAgainst(EditOperation concurrentOp);

        public override string ToString()
        {
            var preview = Content.Length > 20 ? Content[..20] + "..." : Content;
            return $"{OpType}Op [ID={OperationID}, Doc={DocumentID}, Sess={SessionID}, Pos={PositionIndex}, Content='{preview.Replace("\n", "\\n")}']";
        }
    }
}
