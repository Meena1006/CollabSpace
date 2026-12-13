namespace CollabSpace.Entity
{
    /// <summary>
    /// Concrete edit operation representing a deletion of text starting at a character position.
    /// </summary>
    public class DeleteOperation : EditOperation
    {
        public DeleteOperation()
        {
            OpType = "Delete";
        }

        public DeleteOperation(long operationId, int documentId, int sessionId, int positionIndex, string content, DateTime appliedAt)
            : base(operationId, documentId, sessionId, "Delete", positionIndex, content, appliedAt)
        {
        }

        public DeleteOperation(long operationId, int documentId, int sessionId, int positionIndex, string content)
            : base(operationId, documentId, sessionId, "Delete", positionIndex, content, DateTime.UtcNow)
        {
        }

        public DeleteOperation(int documentId, int sessionId, int positionIndex, string content)
            : base(0, documentId, sessionId, "Delete", positionIndex, content, DateTime.UtcNow)
        {
        }

        public override string ApplyTo(string currentText)
        {
            if (string.IsNullOrEmpty(currentText) || PositionIndex >= currentText.Length)
                return currentText ?? string.Empty;

            var pos = Math.Clamp(PositionIndex, 0, currentText.Length);
            var len = Math.Min(Content.Length, currentText.Length - pos);
            if (len <= 0) return currentText;

            return currentText.Remove(pos, len);
        }

        public override EditOperation TransformAgainst(EditOperation concurrentOp)
        {
            ArgumentNullException.ThrowIfNull(concurrentOp);

            var newPos = PositionIndex;
            var newContent = Content;

            if (concurrentOp is InsertOperation otherInsert)
            {
                if (PositionIndex >= otherInsert.PositionIndex)
                {
                    newPos += otherInsert.Content.Length;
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
                else if (PositionIndex >= delStart && PositionIndex < delEnd)
                {
                    // Overlapping delete: characters already removed
                    var overlap = Math.Min(Content.Length, delEnd - PositionIndex);
                    if (overlap >= Content.Length)
                    {
                        newContent = string.Empty;
                    }
                    else
                    {
                        newContent = Content[overlap..];
                    }
                    newPos = delStart;
                }
            }

            return new DeleteOperation(
                OperationID,
                DocumentID,
                SessionID,
                newPos,
                newContent,
                AppliedAt);
        }
    }
}
