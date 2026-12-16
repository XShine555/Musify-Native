using Musify.Native.Core.Localization;

namespace Musify.Native.Core.Errors
{
    // Thrown before any request is sent when an operation needs an account and nobody is signed in.
    public sealed class SignInRequiredException : UserMessageException
    {
        public SignInRequiredException()
            : base(UiText.SignInRequired)
        {
        }
    }
}
