using Musify.Native.Core.Localization;

namespace Musify.Native.Core.Errors
{
    public sealed class SignInRequiredException : UserMessageException
    {
        public SignInRequiredException()
            : base(UiText.SignInRequired)
        {
        }
    }
}
