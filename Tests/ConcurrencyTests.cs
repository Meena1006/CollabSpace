using Moq;
using NUnit.Framework;
using CollabSpace.Dao;
using CollabSpace.Entity;
using CollabSpace.Service;
using CollabSpace.Util;

namespace CollabSpace.Tests
{
    public class ConcurrencyTests
    {
        [Test]
        public void TC07_Concurrency_OperationsInDifferentArrivalOrders_ConvergeToDeterministicState()
        {
            var concurrentOperations = Enumerable.Range(0, 6)
                .Select(index => new InsertOperation(index + 1, 1, index + 10, 0, ((char)('A' + index)).ToString())
                {
                    BaseRevision = 0
                })
                .ToDictionary(operation => operation.SessionID);
            var arrivalOrders = new[]
            {
                new[] { 10, 11, 12, 13, 14, 15 },
                new[] { 15, 14, 13, 12, 11, 10 },
                new[] { 12, 10, 15, 11, 14, 13 }
            };

            var finalStates = arrivalOrders.Select(order =>
            {
                var merger = new OperationMerger();
                merger.SetDocumentState(1, "Document Start");
                foreach (var sessionId in order)
                    merger.Merge(1, concurrentOperations[sessionId]);
                return merger.GetDocumentState(1);
            });

            Assert.That(finalStates, Is.All.EqualTo("ABCDEFDocument Start"));
        }

        [Test]
        public void TC08_Analytics_NormalData_EmptyList_AndTies_HandledCorrectly()
        {
            var service = new CollabSpaceServiceImpl(
                new Mock<IUserDao>().Object,
                new Mock<IDocumentDao>().Object,
                new Mock<ISessionDao>().Object,
                new Mock<IEditOperationDao>().Object,
                new Mock<IDocumentSnapshotDao>().Object);

            // Test 1: Empty collections
            var emptyStale = service.GetStaleSessions(new List<Session>(), DateTime.UtcNow, TimeSpan.FromMinutes(2));
            Assert.That(emptyStale, Is.Empty);

            var emptyActiveDocs = service.GetMostActiveDocuments(new List<Document>(), new List<EditOperation>(), 5);
            Assert.That(emptyActiveDocs, Is.Empty);

            var emptyOpCounts = service.GetOperationCountByType(new List<EditOperation>());
            Assert.That(emptyOpCounts, Is.Empty);

            // Test 2: Normal data with ties
            var docs = new List<Document>
            {
                new Document(1, "Doc One", 1, DateTime.UtcNow),
                new Document(2, "Doc Two", 2, DateTime.UtcNow),
                new Document(3, "Doc Three", 1, DateTime.UtcNow)
            };
            var now = DateTime.UtcNow;
            var staleSessions = new List<Session>
            {
                new Session(1, 1, 1, now.AddMinutes(-5), now.AddMinutes(-3), "Active"),
                new Session(2, 1, 2, now.AddMinutes(-1), now, "Active")
            };
            var stale = service.GetStaleSessions(staleSessions, now, TimeSpan.FromMinutes(2));
            Assert.That(stale.Select(session => session.SessionID), Is.EqualTo(new[] { 1 }));

            var ops = new List<EditOperation>
            {
                new InsertOperation(1, 1, 10, 0, "A"),
                new InsertOperation(2, 1, 10, 1, "B"),
                new DeleteOperation(3, 2, 20, 0, "C"),
                new DeleteOperation(4, 2, 20, 1, "D"), // Doc 1 and Doc 2 tied with 2 ops each
                new InsertOperation(5, 3, 30, 0, "E")  // Doc 3 has 1 op
            };

            var mostActive = service.GetMostActiveDocuments(docs, ops, 2);
            Assert.That(mostActive, Has.Count.EqualTo(2));
            // Doc 1 and 2 tied at 2 operations
            Assert.That(mostActive[0].OperationCount, Is.EqualTo(2));
            Assert.That(mostActive[1].OperationCount, Is.EqualTo(2));
            Assert.That(mostActive.Select(stat => stat.DocumentID), Is.EqualTo(new[] { 1, 2 }));

            var countsByType = service.GetOperationCountByType(ops);
            Assert.That(countsByType["Insert"], Is.EqualTo(3));
            Assert.That(countsByType["Delete"], Is.EqualTo(2));
        }

        [Test]
        public void PresenceManager_ConcurrentJoinsAndLeaves_MaintainsAccuratePresence()
        {
            var presence = new PresenceManager();

            presence.RegisterSession(1, 100, 1, "User Alpha");
            presence.RegisterSession(2, 100, 2, "User Beta");
            presence.RegisterSession(3, 200, 3, "User Gamma");

            var editorsDoc100 = presence.GetActiveEditors(100);
            Assert.That(editorsDoc100, Has.Count.EqualTo(2));
            Assert.That(editorsDoc100.Any(e => e.UserName == "User Alpha"), Is.True);
            Assert.That(editorsDoc100.Any(e => e.UserName == "User Beta"), Is.True);

            presence.UpdateCursor(1, 45);
            Assert.That(presence.GetActiveEditors(100).First(e => e.SessionID == 1).CursorPosition, Is.EqualTo(45));

            presence.RemoveSession(2);
            Assert.That(presence.GetActiveEditors(100), Has.Count.EqualTo(1));
        }

        [Test]
        public void BroadcastFanOut_NotifiesAllPeersExceptOriginator()
        {
            var mockDocDao = new Mock<IDocumentDao>();
            mockDocDao.Setup(d => d.GetDocumentById(1)).Returns(new Document(1, "Test Doc", 1, DateTime.UtcNow));

            var service = new CollabSpaceServiceImpl(
                new Mock<IUserDao>().Object,
                mockDocDao.Object,
                new Mock<ISessionDao>().Object,
                new Mock<IEditOperationDao>().Object,
                new Mock<IDocumentSnapshotDao>().Object);

            var peer1Received = new List<EditOperation>();
            var peer2Received = new List<EditOperation>();
            var originReceived = new List<EditOperation>();

            service.Subscribe(1, 101, op => originReceived.Add(op), out _);
            service.Subscribe(1, 102, op => peer1Received.Add(op), out _);
            service.Subscribe(1, 103, op => peer2Received.Add(op), out _);

            var op = new InsertOperation(1, 101, 0, "Broadcast Test");
            service.SubmitOperation(101, op);

            // Origin session (101) must NOT receive its own broadcast
            Assert.That(originReceived, Is.Empty);
            // Peer sessions (102 and 103) must receive the broadcast
            Assert.That(peer1Received, Has.Count.EqualTo(1));
            Assert.That(peer2Received, Has.Count.EqualTo(1));
        }

        [Test]
        public void InsertionsAndDeletionsArePersistedInRevisionOrderForPeerPolling()
        {
            var storedOperations = new List<EditOperation>();
            var editDao = new Mock<IEditOperationDao>();
            editDao
                .Setup(d => d.AddOperation(It.IsAny<EditOperation>()))
                .Callback<EditOperation>(storedOperations.Add)
                .Returns(1);
            editDao
                .Setup(d => d.GetOperationsAfterRevision(1, It.IsAny<long>()))
                .Returns<int, long>((documentId, revision) => storedOperations
                    .Where(op => op.DocumentID == documentId && op.Revision > revision)
                    .OrderBy(op => op.Revision)
                    .ToList());

            var documentDao = new Mock<IDocumentDao>();
            documentDao.Setup(d => d.GetDocumentById(1))
                .Returns(new Document(1, "Shared", 1, DateTime.UtcNow, isCollaborative: true));

            var sessionDao = new Mock<ISessionDao>();
            sessionDao.Setup(d => d.GetSessionById(101))
                .Returns(new Session(101, 1, 1, DateTime.UtcNow, DateTime.UtcNow, "Active"));
            sessionDao.Setup(d => d.GetSessionById(102))
                .Returns(new Session(102, 1, 2, DateTime.UtcNow, DateTime.UtcNow, "Active"));

            var service = new CollabSpaceServiceImpl(
                new Mock<IUserDao>().Object,
                documentDao.Object,
                sessionDao.Object,
                editDao.Object,
                new Mock<IDocumentSnapshotDao>().Object);

            service.Subscribe(1, 101, _ => { }, out _);
            service.Subscribe(1, 102, _ => { }, out _);
            service.SubmitOperation(101, new InsertOperation(1, 101, 0, "hello") { BaseRevision = 0 });
            service.SubmitOperation(102, new DeleteOperation(1, 102, 1, "e") { BaseRevision = 1 });

            var peerOperations = service.GetOperationsAfterRevision(1, 0);
            var peerContent = OperationMerger.ApplyOperationsPolymorphically(string.Empty, peerOperations);

            Assert.That(peerOperations.Select(op => op.Revision), Is.EqualTo(new long[] { 1, 2 }));
            Assert.That(peerContent, Is.EqualTo("hllo"));
        }
    }
}
