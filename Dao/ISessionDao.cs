using CollabSpace.Entity;

namespace CollabSpace.Dao
{
    public interface ISessionDao
    {
        int CreateSession(Session session);
        Session? GetSessionById(int sessionId);
        List<Session> GetSessionsByDocument(int documentId);
        List<Session> GetSessionsByStatus(string status);
        List<Session> GetAllSessions();
        bool UpdateSession(Session session);
        bool UpdateHeartbeat(int sessionId, DateTime lastSeenAt);
        bool CloseSession(int sessionId);
    }
}
