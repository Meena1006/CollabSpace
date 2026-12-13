namespace CollabSpace.Exceptions
{
    /// <summary>
    /// Thrown when an edit operation is submitted for an expired or closed session.
    /// </summary>
    public class SessionExpiredException : Exception
    {
        public int SessionID { get; }

        public SessionExpiredException()
            : base("The editing session has expired or is no longer active.")
        {
        }

        public SessionExpiredException(string message)
            : base(message)
        {
        }

        public SessionExpiredException(int sessionId)
            : base($"Editing session '{sessionId}' has been inactive past timeout and is expired/closed.")
        {
            SessionID = sessionId;
        }

        public SessionExpiredException(string message, Exception innerException)
            : base(message, innerException)
        {
        }

        public SessionExpiredException(int sessionId, string message, Exception innerException)
            : base(message, innerException)
        {
            SessionID = sessionId;
        }
    }
}
