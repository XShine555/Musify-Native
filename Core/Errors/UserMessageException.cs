namespace Musify.Native.Core.Errors
{
    // A failure whose text is written for the user. Only this type is shown as it is: the message of any other
    // exception is a diagnostic, and UserFacingError maps those to a fixed text.
    public class UserMessageException : Exception
    {
        public UserMessageException(string userMessage)
            : base(userMessage)
        {
        }

        public UserMessageException(string userMessage, Exception innerException)
            : base(userMessage, innerException)
        {
        }

        public string UserMessage => Message;
    }
}
