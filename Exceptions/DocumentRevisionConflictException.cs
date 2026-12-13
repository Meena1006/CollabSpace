namespace CollabSpace.Exceptions
{
    public sealed class DocumentRevisionConflictException : Exception
    {
        public int DocumentID { get; }
        public long CurrentRevision { get; }

        public DocumentRevisionConflictException(int documentId, long currentRevision)
            : base($"Document {documentId} was restored or changed outside the edit history. Refresh before editing again.")
        {
            DocumentID = documentId;
            CurrentRevision = currentRevision;
        }
    }
}
