namespace CollabSpace.Entity
{
    /// <summary>
    /// Concrete edit operation representing an insertion of text at a given character position.
    /// </summary>
    public class InsertOperation : EditOperation
    {
        public InsertOperation()
        {
            OpType = "Insert";
        }

        public InsertOperation(long operationId, int documentId, int sessionId, int positionIndex, string content, DateTime appliedAt)
            : base(operationId, documentId, sessionId, "Insert", positionIndex, content, appliedAt)
        {
        }

        public InsertOperation(long operationId, int documentId, int sessionId, int positionIndex, string content)
            : base(operationId, documentId, sessionId, "Insert", positionIndex, content, DateTime.UtcNow)
        {
        }

        public InsertOperation(int documentId, int sessionId, int positionIndex, string content)
            : base(0, documentId, sessionId, "Insert", positionIndex, content, DateTime.UtcNow)
        {
        }

        public override string ApplyTo(string currentText)
        {
            currentText ??= string.Empty;
            var pos = Math.Clamp(PositionIndex, 0, currentText.Length);
            return currentText.Insert(pos, Content);
        }

        public override EditOperation TransformAgainst(EditOperation concurrentOp)
        {
            ArgumentNullException.ThrowIfNull(concurrentOp);

            var newPos = PositionIndex;

            if (concurrentOp is InsertOperation otherInsert)
            {
                if (PositionIndex > otherInsert.PositionIndex)
                {
                    newPos += otherInsert.Content.Length;
                }
                else if (PositionIndex == otherInsert.PositionIndex)
                {
                    // Deterministic tie-breaker: smaller SessionID wins left slot, larger shifts right
                    if (SessionID > otherInsert.SessionID)
                    {
                        newPos += otherInsert.Content.Length;
                    }
                }
            }
            else if (concurrentOp is DeleteOperation otherDelete)
            {
                var delStart = otherDelete.PositionIndex;
                var delLen = otherDelete.Content.Length;
                var delEnd = delStart + delLen;

                if (PositionIndex >= delEnd)
                {
                    newPos -= delLen;
                }
                else if (PositionIndex > delStart && PositionIndex < delEnd)
                {
                    newPos = delStart;
                }
            }

            return new InsertOperation(
                OperationID,
                DocumentID,
                SessionID,
                newPos,
                Content,
                AppliedAt);
        }
    }
}
