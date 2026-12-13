using NUnit.Framework;
using CollabSpace.Entity;
using CollabSpace.Exceptions;
using CollabSpace.Util;

namespace CollabSpace.Tests
{
    public class OperationMergerTests
    {
        [Test]
        public void TC01_Merge_TwoNonOverlappingConcurrentInserts_MergesBothCorrectly()
        {
            // Initial document: "Hello World"
            var merger = new OperationMerger();
            int docId = 1;
            merger.SetDocumentState(docId, "Hello World");

            // Editor A inserts " Beautiful" at index 5 (after "Hello")
            var opA = new InsertOperation(1, docId, 10, 5, " Beautiful", DateTime.UtcNow);
            // Editor B inserts "!" at index 11 (after "World")
            var opB = new InsertOperation(2, docId, 20, 11, "!", DateTime.UtcNow);

            // Merge opA then opB
            merger.Merge(docId, opA);
            merger.Merge(docId, opB);

            var finalText = merger.GetDocumentState(docId);
            Assert.That(finalText, Is.EqualTo("Hello Beautiful World!"));
        }

        [Test]
        public void TC02_Merge_TwoOverlappingConcurrentEdits_MergeToConsistentResult()
        {
            // Initial document: "The fast brown fox"
            var merger = new OperationMerger();
            int docId = 2;
            merger.SetDocumentState(docId, "The fast brown fox");

            // Editor A inserts "super " at index 4
            var opInsert = new InsertOperation(1, docId, 10, 4, "super ", DateTime.UtcNow);
            // Editor B concurrently deletes "fast " at index 4
            var opDelete = new DeleteOperation(2, docId, 20, 4, "fast ", DateTime.UtcNow);

            // Apply transformed operations
            merger.Merge(docId, opInsert);
            merger.Merge(docId, opDelete);

            var result = merger.GetDocumentState(docId);
            // "fast " is deleted, "super " is inserted
            Assert.That(result, Does.Contain("super brown fox"));
        }

        [Test]
        public void TC06_Polymorphism_MixedListOfInsertAndDelete_AppliesWithNoTypeChecking()
        {
            var initialText = "Initial Draft";

            // Mixed collection of EditOperation abstract type
            var mixedOps = new List<EditOperation>
            {
                new InsertOperation(1, 1, 1, 0, "CollabSpace: "),
                new DeleteOperation(2, 1, 1, 21, "Draft"),
                new InsertOperation(3, 1, 1, 21, "Final Specification")
            };

            // Call polymorphic helper - no 'if (op is InsertOperation)' in caller
            var finalText = OperationMerger.ApplyOperationsPolymorphically(initialText, mixedOps);

            Assert.That(finalText, Is.EqualTo("CollabSpace: Initial Final Specification"));
        }

        [Test]
        public void SamePositionInserts_DeterministicTieBreaker_OrdersConsistently()
        {
            // Two editors inserting at position 0
            var op1 = new InsertOperation(1, 1, 10, 0, "AAA"); // SessionID = 10
            var op2 = new InsertOperation(2, 1, 20, 0, "BBB"); // SessionID = 20

            // Transform op2 against op1: SessionID 20 > 10, so op2 shifts right
            var op2Transformed = op2.TransformAgainst(op1);
            Assert.That(op2Transformed.PositionIndex, Is.EqualTo(3));

            // Applying op1 then op2Transformed
            var doc1 = op2Transformed.ApplyTo(op1.ApplyTo(""));
            Assert.That(doc1, Is.EqualTo("AAABBB"));
        }

        [Test]
        public void Merge_OperationBasedOnCurrentRevision_IsNotTransformedTwice()
        {
            var merger = new OperationMerger();
            merger.SetDocumentState(1, string.Empty);

            var firstEdit = new InsertOperation(1, 1, 10, 0, "A")
            {
                BaseRevision = 0
            };
            merger.Merge(1, firstEdit);

            var secondEdit = new InsertOperation(2, 1, 20, 1, "B")
            {
                BaseRevision = merger.GetDocumentRevision(1)
            };
            var acceptedEdit = merger.Merge(1, secondEdit);

            Assert.That(acceptedEdit.PositionIndex, Is.EqualTo(1));
            Assert.That(merger.GetDocumentState(1), Is.EqualTo("AB"));
            Assert.That(merger.GetDocumentRevision(1), Is.EqualTo(2));
        }

        [Test]
        public void Merge_RejectsOperationBasedOnStateBeforeSnapshotRestore()
        {
            var merger = new OperationMerger();
            merger.SetDocumentState(1, "restored content", 5);
            var staleOperation = new InsertOperation(1, 1, 10, 0, "stale")
            {
                BaseRevision = 4
            };

            var exception = Assert.Throws<DocumentRevisionConflictException>(() => merger.Merge(1, staleOperation));
            Assert.That(exception!.Message, Is.EqualTo(
                "Document 1 was restored or changed outside the edit history. Refresh before editing again."));
            Assert.That(exception.DocumentID, Is.EqualTo(1));
            Assert.That(exception.CurrentRevision, Is.EqualTo(5));
            Assert.DoesNotThrow(() => merger.Merge(1, new InsertOperation(2, 1, 10, 15, "!") { BaseRevision = 5 }));
        }

        [Test]
        public void InitializeDocumentState_DoesNotReplaceAnAlreadyEditedEmptyDocument()
        {
            var merger = new OperationMerger();
            merger.InitializeDocumentState(1, string.Empty);
            merger.Merge(1, new InsertOperation(1, 1, 10, 0, "A"));

            merger.InitializeDocumentState(1, "stale snapshot");

            Assert.That(merger.GetDocumentState(1), Is.EqualTo("A"));
        }

        [Test]
        public void ReadingMissingDocumentState_DoesNotPreventSnapshotInitialization()
        {
            var merger = new OperationMerger();

            Assert.That(merger.GetDocumentState(1), Is.EqualTo(string.Empty));
            merger.InitializeDocumentState(1, "snapshot content");

            Assert.That(merger.GetDocumentState(1), Is.EqualTo("snapshot content"));
        }

        [Test]
        public void DeleteOperation_BeyondBounds_SafelyClamped()
        {
            var delOp = new DeleteOperation(1, 1, 1, 100, "excess");
            var result = delOp.ApplyTo("short text");
            Assert.That(result, Is.EqualTo("short text"));
        }

        [Test]
        public void InsertOperation_BeyondLength_ClampsToEnd()
        {
            var insertOp = new InsertOperation(1, 1, 1, 50, " appended");
            var result = insertOp.ApplyTo("hello");
            Assert.That(result, Is.EqualTo("hello appended"));
        }
    }
}
