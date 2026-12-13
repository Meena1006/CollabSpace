using System.Collections.Concurrent;
using CollabSpace.Entity;
using CollabSpace.Exceptions;

namespace CollabSpace.Util
{
    /// <summary>
    /// Thread-safe Operational Transformation (OT) merge engine for concurrent document edits.
    /// Ensures eventual consistency and convergence across all connected editors.
    /// </summary>
    public class OperationMerger
    {
        // Tracks current document state in memory per document ID
        private readonly ConcurrentDictionary<int, string> _documentBuffers = new();
        // Tracks applied operation log per document ID
        private readonly ConcurrentDictionary<int, List<EditOperation>> _appliedOperations = new();
        // Per-document lock object for synchronized atomic transformations
        private readonly ConcurrentDictionary<int, object> _documentLocks = new();
        private readonly ConcurrentDictionary<int, long> _documentRevisions = new();
        private readonly ConcurrentDictionary<int, long> _historyBaseRevisions = new();

        /// <summary>
        /// Initializes or overrides the document buffer state with snapshot content.
        /// </summary>
        public void SetDocumentState(int documentId, string content, long revision = 0)
        {
            if (revision < 0)
                throw new ArgumentOutOfRangeException(nameof(revision));

            var docLock = _documentLocks.GetOrAdd(documentId, _ => new object());
            lock (docLock)
            {
                _documentBuffers[documentId] = content ?? string.Empty;
                _appliedOperations[documentId] = new List<EditOperation>();
                _documentRevisions[documentId] = revision;
                _historyBaseRevisions[documentId] = revision;
            }
        }

        public void InitializeDocumentState(int documentId, string content, long revision = 0)
        {
            if (revision < 0)
                throw new ArgumentOutOfRangeException(nameof(revision));

            var docLock = _documentLocks.GetOrAdd(documentId, _ => new object());
            lock (docLock)
            {
                if (_documentBuffers.TryAdd(documentId, content ?? string.Empty))
                {
                    _appliedOperations.TryAdd(documentId, new List<EditOperation>());
                    _documentRevisions.TryAdd(documentId, revision);
                    _historyBaseRevisions.TryAdd(documentId, revision);
                }
            }
        }

        /// <summary>
        /// Retrieves the current text of a document.
        /// </summary>
        public string GetDocumentState(int documentId)
        {
            return _documentBuffers.TryGetValue(documentId, out var content)
                ? content
                : string.Empty;
        }

        public bool TryGetDocumentState(int documentId, out string content)
        {
            return _documentBuffers.TryGetValue(documentId, out content!);
        }

        public long GetDocumentRevision(int documentId)
        {
            return _documentRevisions.GetOrAdd(documentId, 0);
        }

        /// <summary>
        /// Transforms and merges an incoming operation into the shared document state.
        /// Returns the transformed operation that was actually applied to the state.
        /// </summary>
        public EditOperation Merge(int documentId, EditOperation incomingOp)
        {
            ArgumentNullException.ThrowIfNull(incomingOp);

            var docLock = _documentLocks.GetOrAdd(documentId, _ => new object());

            lock (docLock)
            {
                var history = _appliedOperations.GetOrAdd(documentId, _ => new List<EditOperation>());
                var currentText = _documentBuffers.GetOrAdd(documentId, string.Empty);

                var currentRevision = _documentRevisions.GetOrAdd(documentId, 0);
                var historyBaseRevision = _historyBaseRevisions.GetOrAdd(documentId, 0);
                if (incomingOp.BaseRevision < historyBaseRevision)
                    throw new DocumentRevisionConflictException(documentId, currentRevision);
                var baseRevision = Math.Min(incomingOp.BaseRevision, currentRevision);

                // Transform only against operations the submitting editor has not seen yet.
                var transformedOp = incomingOp;
                foreach (var pastOp in history)
                {
                    if (pastOp.Revision > baseRevision)
                    {
                        transformedOp = transformedOp.TransformAgainst(pastOp);
                    }
                }

                // Apply the transformed operation polymorphically
                var updatedText = transformedOp.ApplyTo(currentText);
                _documentBuffers[documentId] = updatedText;

                transformedOp.BaseRevision = incomingOp.BaseRevision;
                transformedOp.Revision = currentRevision + 1;
                history.Add(transformedOp);
                _documentRevisions[documentId] = transformedOp.Revision;

                return transformedOp;
            }
        }

        /// <summary>
        /// Demonstrates polymorphism: plays back a mixed collection of EditOperation
        /// without checking concrete type in caller.
        /// </summary>
        public static string ApplyOperationsPolymorphically(string initialText, IEnumerable<EditOperation> operations)
        {
            var text = initialText ?? string.Empty;
            foreach (var op in operations)
            {
                text = op.ApplyTo(text);
            }
            return text;
        }

        /// <summary>
        /// Resolves two concurrent operations O1 and O2 into transformed operations O1' and O2'
        /// such that applying O1 then O2' yields the exact same document as applying O2 then O1'.
        /// </summary>
        public static (EditOperation O1Transformed, EditOperation O2Transformed) TransformPair(EditOperation o1, EditOperation o2)
        {
            var o1Prime = o1.TransformAgainst(o2);
            var o2Prime = o2.TransformAgainst(o1);
            return (o1Prime, o2Prime);
        }
    }
}
