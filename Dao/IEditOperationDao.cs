using CollabSpace.Entity;

namespace CollabSpace.Dao
{
    public interface IEditOperationDao
    {
        long AddOperation(EditOperation op);
        int AddOperationsBatch(IEnumerable<EditOperation> ops);
        List<EditOperation> GetOperationsByDocument(int documentId);
        List<EditOperation> GetOperationsAfterRevision(int documentId, long revision);
        List<EditOperation> GetAllOperations();
    }
}
