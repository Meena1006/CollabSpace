using System.Collections.Concurrent;
using System.Diagnostics;
using CollabSpace.Dao;
using CollabSpace.Entity;
using CollabSpace.Exceptions;
using CollabSpace.Service;
using CollabSpace.Util;
using Moq;
using NUnit.Framework;

namespace CollabSpace.Tests;
//dotnet test Tests/CollabSpace.Tests.csproj
public class AcceptanceTests
{
    private static CollabSpaceServiceImpl CreateService(
        Mock<IDocumentDao>? documentDao = null,
        Mock<IUserDao>? userDao = null,
        Mock<ISessionDao>? sessionDao = null,
        Mock<IEditOperationDao>? editOperationDao = null,
        Mock<IDocumentSnapshotDao>? snapshotDao = null)
    {
        return new CollabSpaceServiceImpl(
            (userDao ?? new Mock<IUserDao>()).Object,
            (documentDao ?? new Mock<IDocumentDao>()).Object,
            (sessionDao ?? new Mock<ISessionDao>()).Object,
            (editOperationDao ?? new Mock<IEditOperationDao>()).Object,
            (snapshotDao ?? new Mock<IDocumentSnapshotDao>()).Object);
    }
    private static IEnumerable<TestCaseData> NonOverlappingInsertCases()
    {
        yield return new TestCaseData("abcdef", 1, "X", 5, "Y", "aXbcdeYf");
        yield return new TestCaseData("abcdef", 5, "Y", 1, "X", "aXbcdeYf");
        yield return new TestCaseData("12345", 0, "<", 5, ">", "<12345>");
    }

    [TestCaseSource(nameof(NonOverlappingInsertCases))]
    public void TC01_Merge_NonOverlappingConcurrentInsertsAreMerged(
        string initialText,
        int firstPosition,
        string firstText,
        int secondPosition,
        string secondText,
        string expectedText)
    {
        var merger = new OperationMerger();
        merger.SetDocumentState(1, initialText);
        merger.Merge(1, new InsertOperation(1, 1, 10, firstPosition, firstText) { BaseRevision = 0 });
        merger.Merge(1, new InsertOperation(2, 1, 20, secondPosition, secondText) { BaseRevision = 0 });

        Assert.That(merger.GetDocumentState(1), Is.EqualTo(expectedText));
        TestContext.Progress.WriteLine("TC01 passed");
    }

    private static IEnumerable<TestCaseData> OverlappingEditCases()
    {
        yield return new TestCaseData("abcdef", 2, "X", 2, "cd", true, "abXef");
        yield return new TestCaseData("abcdef", 2, "X", 2, "cd", false, "abXef");
        yield return new TestCaseData("abcdefgh", 3, "ZZ", 3, "def", true, "abcZZgh");
    }

    [TestCaseSource(nameof(OverlappingEditCases))]
    public void TC02_Merge_OverlappingInsertAndDeleteHaveConsistentResult(
        string initialText,
        int insertPosition,
        string insertedText,
        int deletePosition,
        string deletedText,
        bool insertFirst,
        string expectedText)
    {
        var insert = new InsertOperation(1, 1, 10, insertPosition, insertedText) { BaseRevision = 0 };
        var delete = new DeleteOperation(2, 1, 20, deletePosition, deletedText) { BaseRevision = 0 };
        var merger = new OperationMerger();
        merger.SetDocumentState(1, initialText);

        if (insertFirst)
        {
            merger.Merge(1, insert);
            merger.Merge(1, delete);
        }
        else
        {
            merger.Merge(1, delete);
            merger.Merge(1, insert);
        }

        Assert.That(merger.GetDocumentState(1), Is.EqualTo(expectedText));
        TestContext.Progress.WriteLine("TC02 passed");
    }

    [TestCase(119, false)]
    [TestCase(120, true)]
    [TestCase(121, true)]
    public void TC03_Session_StaleSweepClosesSessionsAtTwoMinutes(int heartbeatAgeSeconds, bool shouldClose)
    {
        var now = DateTime.UtcNow;
        var session = new Session(10, 1, 5, now.AddMinutes(-5), now.AddSeconds(-heartbeatAgeSeconds), "Active");
        var sessionDao = new Mock<ISessionDao>();
        sessionDao.Setup(dao => dao.GetSessionsByStatus("Active")).Returns(new List<Session> { session });
        using var cleanup = new SessionCleanupService(
            sessionDao.Object,
            staleThreshold: TimeSpan.FromSeconds(120));

        var closedCount = cleanup.PerformSweep(now);

        Assert.That(closedCount, Is.EqualTo(shouldClose ? 1 : 0));
        Assert.That(session.Status, Is.EqualTo(shouldClose ? "Expired" : "Active"));
        sessionDao.Verify(dao => dao.UpdateSession(session), shouldClose ? Times.Once() : Times.Never());
        TestContext.Progress.WriteLine("TC03 passed");
    }

    [TestCase("Expired")]
    [TestCase("Closed")]
    public void TC04_Exceptions_SubmittingForExpiredSessionThrowsSessionExpiredException(string status)
    {
        const int sessionId = 50;
        var sessionDao = new Mock<ISessionDao>();
        sessionDao.Setup(dao => dao.GetSessionById(sessionId))
            .Returns(new Session(sessionId, 1, 10, DateTime.UtcNow.AddMinutes(-10), DateTime.UtcNow, status));
        var service = CreateService(sessionDao: sessionDao);

        var exception = Assert.Throws<SessionExpiredException>(() =>
            service.SubmitOperation(sessionId, new InsertOperation(1, sessionId, 0, "Hello")));

        Assert.That(exception!.SessionID, Is.EqualTo(sessionId));
        TestContext.Progress.WriteLine("TC04 passed");
    }

    [Test]
    public void TC04b_Exceptions_SubmittingAfterTenSecondsOfInactivityExpiresSessionWithoutWriting()
    {
        const int sessionId = 51;
        var session = new Session(
            sessionId,
            1,
            10,
            DateTime.UtcNow.AddMinutes(-1),
            DateTime.UtcNow.AddSeconds(-11),
            "Active");
        var sessionDao = new Mock<ISessionDao>();
        var editOperationDao = new Mock<IEditOperationDao>();
        sessionDao.Setup(dao => dao.GetSessionById(sessionId)).Returns(session);
        var service = CreateService(sessionDao: sessionDao, editOperationDao: editOperationDao);

        Assert.Throws<SessionExpiredException>(() =>
            service.SubmitOperation(sessionId, new InsertOperation(1, sessionId, 0, "late edit")));

        Assert.That(session.Status, Is.EqualTo("Expired"));
        sessionDao.Verify(dao => dao.UpdateSession(session), Times.Once());
        editOperationDao.Verify(dao => dao.AddOperation(It.IsAny<EditOperation>()), Times.Never());
    }

    [TestCase(404)]
    [TestCase(999)]
    public void TC05_Exceptions_MissingDocumentSnapshotThrowsWithCorrectMessage(int documentId)
    {
        var documentDao = new Mock<IDocumentDao>();
        documentDao.Setup(dao => dao.GetDocumentById(documentId)).Returns((Document?)null);
        var service = CreateService(documentDao: documentDao);

        var exception = Assert.Throws<DocumentNotFoundException>(() => service.GetDocumentSnapshot(documentId));

        Assert.That(exception!.DocumentID, Is.EqualTo(documentId));
        Assert.That(exception.Message, Is.EqualTo($"Document with ID '{documentId}' does not exist."));
        TestContext.Progress.WriteLine("TC05 passed");
    }

    private static IEnumerable<TestCaseData> MixedOperationCases()
    {
        yield return new TestCaseData(
            "Initial Draft",
            new EditOperation[]
            {
                new InsertOperation(1, 1, 1, 0, "CollabSpace: "),
                new DeleteOperation(2, 1, 1, 21, "Draft"),
                new InsertOperation(3, 1, 1, 21, "Final Specification")
            },
            "CollabSpace: Initial Final Specification");

        yield return new TestCaseData(
            "abcXYZ",
            new EditOperation[]
            {
                new DeleteOperation(1, 1, 1, 3, "XYZ"),
                new InsertOperation(2, 1, 1, 3, "123")
            },
            "abc123");

        yield return new TestCaseData(
            "Hello World",
            new EditOperation[]
            {
                new InsertOperation(1, 1, 1, 11, "!"),
                new DeleteOperation(2, 1, 1, 6, "World")
            },
            "Hello !");
    }

    [TestCaseSource(nameof(MixedOperationCases))]
    public void TC06_Polymorphism_MixedOperationsApplyWithoutCallerTypeChecks(
        string initialText,
        EditOperation[] operations,
        string expectedText)
    {
        var result = OperationMerger.ApplyOperationsPolymorphically(initialText, operations);

        Assert.That(result, Is.EqualTo(expectedText));
        TestContext.Progress.WriteLine("TC06 passed");
    }

    private static IEnumerable<TestCaseData> ConcurrentArrivalOrders()
    {
        yield return new TestCaseData(new[] { 10, 11, 12, 13, 14, 15 });
        yield return new TestCaseData(new[] { 15, 14, 13, 12, 11, 10 });
        yield return new TestCaseData(new[] { 12, 10, 15, 11, 14, 13 });
    }

    [TestCaseSource(nameof(ConcurrentArrivalOrders))]
    public void TC07_Concurrency_ConcurrentInsertsConvergeAcrossArrivalOrders(int[] arrivalOrder)
    {
        var operations = Enumerable.Range(0, 6)
            .Select(index => new InsertOperation(index + 1, 1, index + 10, 0, ((char)('A' + index)).ToString())
            {
                BaseRevision = 0
            })
            .ToDictionary(operation => operation.SessionID);
        var merger = new OperationMerger();
        merger.SetDocumentState(1, "Document Start");

        foreach (var sessionId in arrivalOrder)
            merger.Merge(1, operations[sessionId]);

        Assert.That(merger.GetDocumentState(1), Is.EqualTo("ABCDEFDocument Start"));
        TestContext.Progress.WriteLine("TC07 passed");
    }

    [TestCase("empty")]
    [TestCase("normal")]
    [TestCase("ties")]
    public void TC08_Analytics_StaleSessionsAndDocumentRankingHandleDataAndTies(string scenario)
    {
        var service = CreateService();
        var now = DateTime.UtcNow;
        var sessions = new List<Session>();
        var documents = new List<Document>();
        var operations = new List<EditOperation>();

        if (scenario == "normal")
        {
            sessions.Add(new Session(1, 1, 1, now.AddMinutes(-5), now.AddMinutes(-3), "Active"));
            sessions.Add(new Session(2, 1, 2, now.AddMinutes(-1), now, "Active"));
            documents.Add(new Document(1, "One", 1, now));
            documents.Add(new Document(2, "Two", 1, now));
            operations.Add(new InsertOperation(1, 1, 10, 0, "A"));
            operations.Add(new DeleteOperation(2, 1, 10, 0, "A"));
            operations.Add(new InsertOperation(3, 2, 20, 0, "B"));
        }
        else if (scenario == "ties")
        {
            documents.Add(new Document(1, "One", 1, now));
            documents.Add(new Document(2, "Two", 1, now));
            documents.Add(new Document(3, "Three", 1, now));
            operations.Add(new InsertOperation(1, 1, 10, 0, "A"));
            operations.Add(new InsertOperation(2, 1, 10, 1, "B"));
            operations.Add(new DeleteOperation(3, 2, 20, 0, "C"));
            operations.Add(new DeleteOperation(4, 2, 20, 1, "D"));
            operations.Add(new InsertOperation(5, 3, 30, 0, "E"));
        }

        var staleSessions = service.GetStaleSessions(sessions, now, TimeSpan.FromMinutes(2));
        var mostActive = service.GetMostActiveDocuments(documents, operations, 2);

        if (scenario == "empty")
        {
            Assert.That(staleSessions, Is.Empty);
            Assert.That(mostActive, Is.Empty);
        }
        else if (scenario == "normal")
        {
            Assert.That(staleSessions.Select(session => session.SessionID), Is.EqualTo(new[] { 1 }));
            Assert.That(mostActive.Select(stat => stat.DocumentID), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(mostActive.Select(stat => stat.OperationCount), Is.EqualTo(new[] { 2, 1 }));
        }
        else
        {
            Assert.That(staleSessions, Is.Empty);
            Assert.That(mostActive.Select(stat => stat.DocumentID), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(mostActive.Select(stat => stat.OperationCount), Is.EqualTo(new[] { 2, 2 }));
        }

        TestContext.Progress.WriteLine("TC08 passed");
    }

    [TestCase(1, false)]
    [TestCase(2, true)]
    public void TC09_Service_OpenSessionUsesMockedDaosAndCreatesSessionOnce(int documentId, bool collaborative)
    {
        const int userId = 42;
        var document = new Document(documentId, "Shared notes", userId, DateTime.UtcNow, collaborative);
        var documentDao = new Mock<IDocumentDao>();
        documentDao.Setup(dao => dao.GetDocumentById(documentId)).Returns(document);
        var userDao = new Mock<IUserDao>();
        userDao.Setup(dao => dao.GetUserById(userId)).Returns(new User(userId, "Ada", "Lovelace", "ada@example.com"));
        var sessionDao = new Mock<ISessionDao>();
        sessionDao.Setup(dao => dao.CreateSession(It.IsAny<Session>())).Returns(101);
        var service = CreateService(documentDao, userDao, sessionDao);

        var session = service.OpenSession(documentId, userId);

        Assert.That(session.SessionID, Is.EqualTo(101));
        Assert.That(session.DocumentID, Is.EqualTo(documentId));
        Assert.That(session.UserID, Is.EqualTo(userId));
        sessionDao.Verify(dao => dao.CreateSession(It.IsAny<Session>()), Times.Once);
        TestContext.Progress.WriteLine("TC09 passed");
    }

    [Test]
    public void TC10_Latency_ThirtyEditorsAcrossTenDocumentsReachPeersUnder300Milliseconds()
    {
        var documents = Enumerable.Range(1, 10)
            .ToDictionary(id => id, id => new Document(id, $"Shared document {id}", 1, DateTime.UtcNow, true));
        var sessions = Enumerable.Range(1, 30)
            .Select(id => new Session(id, ((id - 1) % 10) + 1, id, DateTime.UtcNow, DateTime.UtcNow, "Active"))
            .ToArray();
        var documentDao = new Mock<IDocumentDao>();
        documentDao.Setup(dao => dao.GetDocumentById(It.IsAny<int>()))
            .Returns<int>(id => documents.TryGetValue(id, out var document) ? document : null);
        var sessionDao = new Mock<ISessionDao>();
        sessionDao.Setup(dao => dao.GetSessionById(It.IsAny<int>()))
            .Returns<int>(id => sessions.SingleOrDefault(session => session.SessionID == id));
        sessionDao.Setup(dao => dao.UpdateHeartbeat(It.IsAny<int>(), It.IsAny<DateTime>())).Returns(true);
        var editOperationDao = new Mock<IEditOperationDao>();
        editOperationDao.Setup(dao => dao.AddOperation(It.IsAny<EditOperation>())).Returns(1);
        var service = CreateService(
            documentDao: documentDao,
            sessionDao: sessionDao,
            editOperationDao: editOperationDao);
        var latencies = new ConcurrentBag<double>();
        var deliveriesByOperation = new Dictionary<int, int>();
        var currentOperationSessionId = 0;
        var operationStartedAt = 0L;

        foreach (var session in sessions)
        {
            service.Subscribe(session.DocumentID, session.SessionID, _ =>
            {
                latencies.Add(Stopwatch.GetElapsedTime(operationStartedAt).TotalMilliseconds);
                deliveriesByOperation[currentOperationSessionId]++;
            }, out _);
        }

        foreach (var session in sessions)
        {
            currentOperationSessionId = session.SessionID;
            deliveriesByOperation[currentOperationSessionId] = 0;
            operationStartedAt = Stopwatch.GetTimestamp();
            service.SubmitOperation(
                session.SessionID,
                new InsertOperation(session.DocumentID, session.SessionID, 0, "edit"));

            Assert.That(deliveriesByOperation[currentOperationSessionId], Is.EqualTo(2));
        }

        Assert.That(latencies, Has.Count.EqualTo(60));
        Assert.That(latencies, Is.All.LessThan(300.0));
        TestContext.Progress.WriteLine("TC10 passed");
    }


}
