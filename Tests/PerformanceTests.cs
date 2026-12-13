using Moq;
using NUnit.Framework;
using CollabSpace.Dao;
using CollabSpace.Entity;
using CollabSpace.Service;
using CollabSpace.Util;
using System.Diagnostics;

namespace CollabSpace.Tests
{
    public class PerformanceTests
    {
        [Test]
        public void TC10_Latency_30SimulatedEditorsAcross10SharedDocuments_EachPeerReceivesUnder300ms()
        {
            var mockUserDao = new Mock<IUserDao>();
            var mockDocDao = new Mock<IDocumentDao>();
            var mockSessionDao = new Mock<ISessionDao>();
            var mockEditOpDao = new Mock<IEditOperationDao>();
            var mockSnapshotDao = new Mock<IDocumentSnapshotDao>();
            var documents = Enumerable.Range(1, 10)
                .ToDictionary(id => id, id => new Document(id, $"Shared document {id}", 1, DateTime.UtcNow, true));
            var sessions = Enumerable.Range(1, 30)
                .Select(id => new Session(id, ((id - 1) % 10) + 1, id, DateTime.UtcNow, DateTime.UtcNow, "Active"))
                .ToArray();

            mockDocDao.Setup(d => d.GetDocumentById(It.IsAny<int>()))
                .Returns<int>(id => documents.TryGetValue(id, out var document) ? document : null);
            mockSessionDao.Setup(d => d.GetSessionById(It.IsAny<int>()))
                .Returns<int>(id => sessions.SingleOrDefault(session => session.SessionID == id));
            mockSessionDao.Setup(d => d.UpdateHeartbeat(It.IsAny<int>(), It.IsAny<DateTime>())).Returns(true);
            mockEditOpDao.Setup(d => d.AddOperation(It.IsAny<EditOperation>())).Returns(1);

            var service = new CollabSpaceServiceImpl(
                mockUserDao.Object,
                mockDocDao.Object,
                mockSessionDao.Object,
                mockEditOpDao.Object,
                mockSnapshotDao.Object,
                new OperationMerger(),
                new PresenceManager(),
                new LatencyTracker());
            var deliveryLatenciesMs = new List<double>();
            var deliveredByOperation = new Dictionary<int, int>();
            var operationStartedAt = 0L;
            var operationSessionId = 0;

            foreach (var session in sessions)
            {
                service.Subscribe(session.DocumentID, session.SessionID, _ =>
                {
                    deliveryLatenciesMs.Add(Stopwatch.GetElapsedTime(operationStartedAt).TotalMilliseconds);
                    deliveredByOperation[operationSessionId]++;
                }, out _);
            }

            foreach (var session in sessions)
            {
                operationSessionId = session.SessionID;
                deliveredByOperation[operationSessionId] = 0;
                operationStartedAt = Stopwatch.GetTimestamp();
                service.SubmitOperation(
                    session.SessionID,
                    new InsertOperation(session.DocumentID, session.SessionID, 0, "edit"));

                Assert.That(deliveredByOperation[operationSessionId], Is.EqualTo(2),
                    $"Operation from session {session.SessionID} was not delivered to both peers.");
            }

            Assert.That(deliveryLatenciesMs, Has.Count.EqualTo(60));
            Assert.That(deliveryLatenciesMs, Is.All.LessThan(300.0));
        }
    }
}
