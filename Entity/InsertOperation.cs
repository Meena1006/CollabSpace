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


//This method implements part of the Operational Transformation algorithm.
//Operational Transformation is a technique used in collaborative editing systems to adjust operations 
// when multiple users edit the same document concurrently.
        public override EditOperation TransformAgainst(EditOperation concurrentOp)
        {
            ArgumentNullException.ThrowIfNull(concurrentOp);

            var newPos = PositionIndex;
            //It checks whether the object is an InsertOperation
            if (concurrentOp is InsertOperation otherInsert)
            {
                //Case 1: Other insertion happens before our insertion
                if (PositionIndex > otherInsert.PositionIndex)
                {
                    newPos += otherInsert.Content.Length;
                }//Case 2: Both users insert at the same position
                else if (PositionIndex == otherInsert.PositionIndex)
                {
                    // deterministically break ties: smaller SessionID wins left slot, larger shifts right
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

                //Insert after deleted section
                if (PositionIndex >= delEnd)
                {
                    newPos -= delLen;
                } //Insert inside deleted section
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
