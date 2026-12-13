namespace CollabSpace.Entity
{
    /// <summary>
    /// Represents a document entity created and shared across users.
    /// </summary>
    public class Document
    {
        private int _documentId;
        private string _title = string.Empty;
        private int _ownerId;
        private DateTime _createdAt;
        private string _content = string.Empty;
        private long _revision;

        public int DocumentID
        {
            get => _documentId;
            set
            {
                if (value < 0)
                    throw new ArgumentException("DocumentID cannot be negative.", nameof(value));
                _documentId = value;
            }
        }

        public string Title
        {
            get => _title;
            set
            {
                if (string.IsNullOrWhiteSpace(value))
                    throw new ArgumentException("Title cannot be empty or whitespace.", nameof(value));
                _title = value.Trim();
            }
        }

        public int OwnerID
        {
            get => _ownerId;
            set
            {
                if (value < 0)
                    throw new ArgumentException("OwnerID cannot be negative.", nameof(value));
                _ownerId = value;
            }
        }

        public DateTime CreatedAt
        {
            get => _createdAt;
            set => _createdAt = value;
        }

        public bool IsCollaborative { get; set; }

        public string Content
        {
            get => _content;
            set => _content = value ?? string.Empty;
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

        public Document()
        {
            _createdAt = DateTime.UtcNow;
        }

        public Document(int documentId, string title, int ownerId, DateTime createdAt, bool isCollaborative = false)
        {
            DocumentID = documentId;
            Title = title;
            OwnerID = ownerId;
            CreatedAt = createdAt;
            IsCollaborative = isCollaborative;
        }

        public Document(string title, int ownerId, bool isCollaborative = false)
            : this(0, title, ownerId, DateTime.UtcNow, isCollaborative)
        {
        }

        public bool CanBeAccessedBy(int userId)
        {
            return IsCollaborative || OwnerID == userId;
        }

        public override string ToString()
        {
            var visibility = IsCollaborative ? "Collaborative" : "Private";
            return $"Document [ID={DocumentID}, Title='{Title}', OwnerID={OwnerID}, Visibility={visibility}, CreatedAt={CreatedAt:yyyy-MM-dd HH:mm:ss}]";
        }
    }
}
