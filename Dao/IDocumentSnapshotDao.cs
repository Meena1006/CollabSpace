using CollabSpace.Entity;

namespace CollabSpace.Dao
{
    public interface IDocumentSnapshotDao
    {
        int CreateSnapshot(DocumentSnapshot snapshot);
        DocumentSnapshot? GetLatestSnapshot(int documentId);
        DocumentSnapshot? GetSnapshotById(int snapshotId);
        List<DocumentSnapshot> GetSnapshotsByDocument(int documentId);
    }
}
