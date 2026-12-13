using CollabSpace.Entity;

namespace CollabSpace.Dao
{
    public interface IDocumentDao
    {
        bool SupportsCrossProcessCollaboration { get; }
        int CreateDocument(Document document);
        Document? GetDocumentById(int documentId);
        long GetDocumentRevision(int documentId);
        List<Document> GetAllDocuments();
        EditOperation ApplyCollaborativeOperation(EditOperation operation);
        bool UpdateDocumentContent(int documentId, string content);
        bool UpdateDocument(Document document);
        bool DeleteDocument(int documentId);
    }
}
