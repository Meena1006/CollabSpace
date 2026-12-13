using Moq;
using NUnit.Framework;
using CollabSpace.Dao;
using CollabSpace.Entity;
using CollabSpace.Exceptions;
using CollabSpace.Service;
using CollabSpace.Util;

namespace CollabSpace.Tests
{
    public class SessionServiceTests
    {
        private Mock<ISessionDao> _mockSessionDao = null!;
        private Mock<IUserDao> _mockUserDao = null!;
        private Mock<IDocumentDao> _mockDocDao = null!;
        private Mock<IEditOperationDao> _mockEditOpDao = null!;
        private Mock<IDocumentSnapshotDao> _mockSnapshotDao = null!;
        private CollabSpaceServiceImpl _service = null!;

        [SetUp]
        public void SetUp()
        {
            _mockSessionDao = new Mock<ISessionDao>();
            _mockUserDao = new Mock<IUserDao>();
            _mockDocDao = new Mock<IDocumentDao>();
            _mockEditOpDao = new Mock<IEditOperationDao>();
            _mockSnapshotDao = new Mock<IDocumentSnapshotDao>();

            _service = new CollabSpaceServiceImpl(
                _mockUserDao.Object,
                _mockDocDao.Object,
                _mockSessionDao.Object,
                _mockEditOpDao.Object,
                _mockSnapshotDao.Object);
        }

        [Test]
        public void TC04_SubmitOperation_ForExpiredSession_ThrowsSessionExpiredException()
        {
            // Arrange
            int sessionId = 50;
            var expiredSession = new Session(sessionId, 1, 10, DateTime.UtcNow.AddMinutes(-10), DateTime.UtcNow.AddMinutes(-5), "Expired");
            _mockSessionDao.Setup(s => s.GetSessionById(sessionId)).Returns(expiredSession);

            var op = new InsertOperation(1, sessionId, 0, "Hello");

            // Act & Assert
            var ex = Assert.Throws<SessionExpiredException>(() => _service.SubmitOperation(sessionId, op));
            Assert.That(ex!.SessionID, Is.EqualTo(sessionId));
            Assert.That(ex.Message, Does.Contain("expired").IgnoreCase);

            var activeSession = new Session(sessionId, 1, 10, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow, "Active");
            _mockSessionDao.Setup(s => s.GetSessionById(sessionId)).Returns(activeSession);
            _mockDocDao.Setup(d => d.GetDocumentById(1))
                .Returns(new Document(1, "Active document", 10, DateTime.UtcNow));
            Assert.DoesNotThrow(() => _service.SubmitOperation(sessionId, new InsertOperation(1, sessionId, 0, "valid")));
        }

        [TestCase(119, false)] // 119s: less than 120s threshold, remains Active
        [TestCase(120, true)]  // 120s: boundary threshold, expires
        [TestCase(121, true)]  // 121s: exceeds 120s threshold, expires
        public void TC03_SessionCleanupSweep_BoundaryTests_CorrectlyIdentifiesStaleSessions(int ageSeconds, bool shouldExpire)
        {
            // Arrange
            var now = DateTime.UtcNow;
            var session = new Session(10, 1, 5, now.AddSeconds(-200), now.AddSeconds(-ageSeconds), "Active");
            var sessions = new List<Session> { session };

            _mockSessionDao.Setup(s => s.GetSessionsByStatus("Active")).Returns(sessions);

            var presence = new PresenceManager();
            presence.RegisterSession(10, 1, 5, "TestUser");
            using var cleanup = new SessionCleanupService(_mockSessionDao.Object, presence, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(120));

            // Act
            var expiredCount = cleanup.PerformSweep(now);

            // Assert
            if (shouldExpire)
            {
                Assert.That(expiredCount, Is.EqualTo(1));
                Assert.That(session.Status, Is.EqualTo("Expired"));
                _mockSessionDao.Verify(s => s.UpdateSession(session), Times.Once);
            }
            else
            {
                Assert.That(expiredCount, Is.EqualTo(0));
                Assert.That(session.Status, Is.EqualTo("Active"));
                _mockSessionDao.Verify(s => s.UpdateSession(session), Times.Never);
            }
        }

        [Test]
        public void Heartbeat_ActiveSession_UpdatesLastSeenAt()
        {
            var initialTime = DateTime.UtcNow.AddMinutes(-1);
            var session = new Session(1, 1, 1, initialTime, initialTime, "Active");

            var newTime = DateTime.UtcNow;
            session.Heartbeat(newTime);

            Assert.That(session.LastSeenAt, Is.EqualTo(newTime));
        }

        [Test]
        public void CloseSession_ActiveSession_MarksStatusClosedAndReleasesLocks()
        {
            int sessionId = 12;
            int docId = 3;
            var session = new Session(sessionId, docId, 2, DateTime.UtcNow, DateTime.UtcNow, "Active");
            _mockSessionDao.Setup(s => s.GetSessionById(sessionId)).Returns(session);

            // Acquire lock first
            _service.LockSection(docId, 0, 50, sessionId);

            // Act
            var closed = _service.CloseSession(sessionId);

            // Assert
            Assert.That(closed, Is.True);
            Assert.That(session.Status, Is.EqualTo("Closed"));
            _mockSessionDao.Verify(s => s.UpdateSession(session), Times.Once);

            // After close, another session should be able to acquire the same range
            var lockReacquired = _service.LockSection(docId, 0, 50, 99);
            Assert.That(lockReacquired, Is.True);
        }
    }
}
