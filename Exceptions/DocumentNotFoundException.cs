namespace CollabSpace.Exceptions
{
    /// <summary>
    /// Thrown when an operation or session references a document ID that does not exist in the system.
    /// </summary>
    public class DocumentNotFoundException : Exception
    {
        public int DocumentID { get; }

        public DocumentNotFoundException()
            : base("The requested document was not found.")
        {
        }

        public DocumentNotFoundException(string message)
            : base(message)
        {
        }

        public DocumentNotFoundException(int documentId)
            : base($"Document with ID '{documentId}' was not found in the system.")
        {
            DocumentID = documentId;
        }

        public DocumentNotFoundException(string message, Exception innerException)
            : base(message, innerException)
        {
        }

        public DocumentNotFoundException(int documentId, string message, Exception innerException)
            : base(message, innerException)
        {
            DocumentID = documentId;
        }
    }
}
