using Moq;
using NUnit.Framework;
using CollabSpace.Dao;
using CollabSpace.Entity;
using CollabSpace.Exceptions;
using CollabSpace.Service;
using CollabSpace.Util;

namespace CollabSpace.Tests
{
    public class DocumentServiceTests
    {
        private Mock<IUserDao> _mockUserDao = null!;
        private Mock<IDocumentDao> _mockDocDao = null!;
        private Mock<ISessionDao> _mockSessionDao = null!;
        private Mock<IEditOperationDao> _mockEditOpDao = null!;
        private Mock<IDocumentSnapshotDao> _mockSnapshotDao = null!;
        private CollabSpaceServiceImpl _service = null!;

        [SetUp]
        public void SetUp()
        {
            _mockUserDao = new Mock<IUserDao>();
            _mockDocDao = new Mock<IDocumentDao>();
            _mockSessionDao = new Mock<ISessionDao>();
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
        public void TC05_GetDocumentSnapshot_WhenDocumentDoesNotExist_ThrowsDocumentNotFoundException()
        {
            // Arrange
            int nonExistentDocId = 999;
            _mockDocDao.Setup(d => d.GetDocumentById(nonExistentDocId)).Returns((Document?)null);

            // Act & Assert
            var ex = Assert.Throws<DocumentNotFoundException>(() => _service.GetDocumentSnapshot(nonExistentDocId));
            Assert.That(ex!.Message, Is.EqualTo("Document with ID '999' does not exist."));
            Assert.That(ex.DocumentID, Is.EqualTo(999));

            _mockDocDao.Setup(d => d.GetDocumentById(nonExistentDocId))
                .Returns(new Document(nonExistentDocId, "Existing", 1, DateTime.UtcNow));
            Assert.DoesNotThrow(() => _service.GetDocumentSnapshot(nonExistentDocId));
        }

        [Test]
        public void TC09_OpenSession_WithMockedDao_CreatesSessionOnceWithoutDatabase()
        {
            // Arrange
            int docId = 1;
            int userId = 42;
            var doc = new Document(docId, "Architecture Plan", userId, DateTime.UtcNow);
            var user = new User(userId, "Ada", "Lovelace", "ada@lovelace.io");

            _mockDocDao.Setup(d => d.GetDocumentById(docId)).Returns(doc);
            _mockUserDao.Setup(u => u.GetUserById(userId)).Returns(user);
            _mockSessionDao.Setup(s => s.CreateSession(It.IsAny<Session>())).Returns(101);

            // Act
            var session = _service.OpenSession(docId, userId);

            // Assert
            Assert.That(session, Is.Not.Null);
            Assert.That(session.DocumentID, Is.EqualTo(docId));
            Assert.That(session.UserID, Is.EqualTo(userId));
            _mockSessionDao.Verify(s => s.CreateSession(It.IsAny<Session>()), Times.Once);
        }

        [Test]
        public void Document_ValidInstantiation_SetsPropertiesCorrectly()
        {
            var doc = new Document(1, "CollabSpace Whitepaper", 5, DateTime.UtcNow);
            Assert.That(doc.Title, Is.EqualTo("CollabSpace Whitepaper"));
            Assert.That(doc.OwnerID, Is.EqualTo(5));
        }

        [Test]
        public void OpenSession_PrivateDocumentsAreOwnerOnly_ButCollaborativeDocumentsAreOpenToUsers()
        {
            var privateDocument = new Document(7, "Private notes", 1, DateTime.UtcNow);
            _mockDocDao.Setup(d => d.GetDocumentById(7)).Returns(privateDocument);

            Assert.Throws<UnauthorizedAccessException>(() => _service.OpenSession(7, 2));
            _mockSessionDao.Verify(s => s.CreateSession(It.IsAny<Session>()), Times.Never);

            var collaborativeDocument = new Document(7, "Team notes", 1, DateTime.UtcNow, isCollaborative: true);
            _mockDocDao.Setup(d => d.GetDocumentById(7)).Returns(collaborativeDocument);
            _mockSessionDao.Setup(s => s.CreateSession(It.IsAny<Session>())).Returns(101);

            var session = _service.OpenSession(7, 2);

            Assert.That(session.SessionID, Is.EqualTo(101));
        }

        [TestCase("")]
        [TestCase("   ")]
        public void Document_InvalidTitle_ThrowsArgumentException(string invalidTitle)
        {
            Assert.Throws<ArgumentException>(() => new Document(invalidTitle, 1));
        }

        [Test]
        public void User_ValidDetails_CreatesUserSuccessfully()
        {
            var user = new User("Alan", "Turing", "alan.turing@enigma.org");
            Assert.That(user.FullName, Is.EqualTo("Alan Turing"));
            Assert.That(user.Email, Is.EqualTo("alan.turing@enigma.org"));
        }

        [TestCase("invalid-email")]
        [TestCase("user@no-tld")]
        [TestCase("@missing-user.com")]
        public void User_InvalidEmail_ThrowsArgumentException(string badEmail)
        {
            Assert.Throws<ArgumentException>(() => new User("Grace", "Hopper", badEmail));
        }

        [Test]
        public void RestoreVersion_ValidSnapshot_OverwritesDocumentContent()
        {
            // Arrange
            int docId = 2;
            int snapshotId = 15;
            var doc = new Document(docId, "Sprint Plan", 1, DateTime.UtcNow);
            var snapshot = new DocumentSnapshot(snapshotId, docId, "# Restored Content v1.0", DateTime.UtcNow.AddDays(-1));

            _mockDocDao.Setup(d => d.GetDocumentById(docId)).Returns(doc);
            _mockDocDao.Setup(d => d.UpdateDocumentContent(docId, snapshot.SnapshotContent)).Returns(true);
            _mockSnapshotDao.Setup(s => s.GetSnapshotById(snapshotId)).Returns(snapshot);

            // Act
            var restored = _service.RestoreVersion(docId, snapshotId);
            var content = _service.GetDocumentSnapshot(docId);

            // Assert
            Assert.That(restored, Is.True);
            Assert.That(content, Is.EqualTo("# Restored Content v1.0"));
            _mockSnapshotDao.Verify(s => s.CreateSnapshot(It.IsAny<DocumentSnapshot>()), Times.Once);
        }

        [Test]
        public void RestoreVersion_CollaborativeDocumentAdvancesRevisionForOtherEditors()
        {
            const int docId = 2;
            const int snapshotId = 15;
            var doc = new Document(docId, "Sprint Plan", 1, DateTime.UtcNow, true)
            {
                Content = "current content",
                Revision = 4
            };
            var snapshot = new DocumentSnapshot(snapshotId, docId, "restored content", DateTime.UtcNow.AddDays(-1));

            _mockDocDao.SetupGet(d => d.SupportsCrossProcessCollaboration).Returns(true);
            _mockDocDao.Setup(d => d.GetDocumentById(docId)).Returns(doc);
            _mockDocDao.Setup(d => d.UpdateDocumentContent(docId, snapshot.SnapshotContent))
                .Callback(() =>
                {
                    doc.Content = snapshot.SnapshotContent;
                    doc.Revision++;
                })
                .Returns(true);
            _mockDocDao.Setup(d => d.GetDocumentRevision(docId)).Returns(() => doc.Revision);
            _mockSnapshotDao.Setup(s => s.GetSnapshotById(snapshotId)).Returns(snapshot);

            Assert.That(_service.RestoreVersion(docId, snapshotId), Is.True);

            Assert.That(_service.GetDocumentRevision(docId), Is.EqualTo(5));
            Assert.That(_service.GetDocumentState(docId).Content, Is.EqualTo(snapshot.SnapshotContent));
        }

        [Test]
        public void DeleteDocument_PrivateDocumentRejectsNonOwner()
        {
            const int docId = 20;
            _mockDocDao.Setup(d => d.GetDocumentById(docId))
                .Returns(new Document(docId, "Private", 1, DateTime.UtcNow));

            Assert.Throws<UnauthorizedAccessException>(() => _service.DeleteDocument(docId, 2));
            _mockDocDao.Verify(d => d.DeleteDocument(docId), Times.Never);
        }

        [Test]
        public void DeleteDocument_CollaborativeDocumentAllowsAnyUser()
        {
            const int docId = 21;
            _mockDocDao.Setup(d => d.GetDocumentById(docId))
                .Returns(new Document(docId, "Shared", 1, DateTime.UtcNow, true));
            _mockDocDao.Setup(d => d.DeleteDocument(docId)).Returns(true);
            _mockSessionDao.Setup(d => d.GetSessionsByDocument(docId)).Returns(new List<Session>());

            Assert.That(_service.DeleteDocument(docId, 2), Is.True);
            _mockDocDao.Verify(d => d.DeleteDocument(docId), Times.Once);
        }

        [Test]
        public void RenameDocument_RequiresOwnerAndPersistsTitle()
        {
            const int docId = 22;
            var document = new Document(docId, "Old title", 1, DateTime.UtcNow, true);
            _mockDocDao.Setup(d => d.GetDocumentById(docId)).Returns(document);
            _mockDocDao.Setup(d => d.UpdateDocument(document)).Returns(true);

            Assert.Throws<UnauthorizedAccessException>(() => _service.RenameDocument(docId, 2, "New title"));
            Assert.That(_service.RenameDocument(docId, 1, " New title "), Is.True);

            Assert.That(document.Title, Is.EqualTo("New title"));
            _mockDocDao.Verify(d => d.UpdateDocument(document), Times.Once);
        }

        [Test]
        public void GetEditorName_ResolvesNameFromSessionAndUser()
        {
            var session = new Session(26, 2, 4, DateTime.UtcNow, DateTime.UtcNow, "Active");
            var user = new User(4, "Ada", "Lovelace", "ada@example.com");
            _mockSessionDao.Setup(d => d.GetSessionById(session.SessionID)).Returns(session);
            _mockUserDao.Setup(d => d.GetUserById(user.UserID)).Returns(user);

            Assert.That(_service.GetEditorName(session.SessionID), Is.EqualTo("Ada Lovelace"));
        }

        [Test]
        public void GetLivePresence_ReturnsActiveNamesAcrossDatabaseSessions()
        {
            const int docId = 23;
            var session = new Session(27, docId, 4, DateTime.UtcNow, DateTime.UtcNow, "Active");
            var user = new User(4, "Ada", "Lovelace", "ada@example.com");
            _mockDocDao.SetupGet(d => d.SupportsCrossProcessCollaboration).Returns(true);
            _mockSessionDao.Setup(d => d.GetSessionsByDocument(docId)).Returns(new List<Session> { session });
            _mockUserDao.Setup(d => d.GetUserById(user.UserID)).Returns(user);

            var editors = _service.GetLivePresence(docId);

            Assert.That(editors, Has.Count.EqualTo(1));
            Assert.That(editors[0].UserName, Is.EqualTo("Ada Lovelace"));
            Assert.That(editors[0].SessionID, Is.EqualTo(session.SessionID));
        }
    }
}
