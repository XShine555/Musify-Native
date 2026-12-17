namespace Musify.Native.Core.Errors
{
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
