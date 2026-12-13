namespace CollabSpace.Entity
{
    /// <summary>
    /// Represents a point-in-time snapshot of the full document content.
    /// </summary>
    public class DocumentSnapshot
    {
        private int _snapshotId;
        private int _documentId;
        private string _snapshotContent = string.Empty;
        private DateTime _takenAt;

        public int SnapshotID
        {
            get => _snapshotId;
            set
            {
                if (value < 0)
                    throw new ArgumentException("SnapshotID cannot be negative.", nameof(value));
                _snapshotId = value;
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

        public string SnapshotContent
        {
            get => _snapshotContent;
            set => _snapshotContent = value ?? string.Empty;
        }

        public DateTime TakenAt
        {
            get => _takenAt;
            set => _takenAt = value;
        }

        public DocumentSnapshot()
        {
            _takenAt = DateTime.UtcNow;
        }

        public DocumentSnapshot(int snapshotId, int documentId, string snapshotContent, DateTime takenAt)
        {
            SnapshotID = snapshotId;
            DocumentID = documentId;
            SnapshotContent = snapshotContent;
            TakenAt = takenAt;
        }

        public DocumentSnapshot(int documentId, string snapshotContent)
            : this(0, documentId, snapshotContent, DateTime.UtcNow)
        {
        }

        public override string ToString()
        {
            var preview = SnapshotContent.Length > 30 ? SnapshotContent[..30] + "..." : SnapshotContent;
            return $"Snapshot [ID={SnapshotID}, DocID={DocumentID}, TakenAt={TakenAt:yyyy-MM-dd HH:mm:ss}, Content='{preview.Replace("\n", "\\n")}']";
        }
    }
}
