namespace Musify.Native.Core.Api.Http
{
    public static class AuthRequirementExtensions
    {
        public static bool IsSignInRequired(this AuthRequirement authentication) => authentication switch
        {
            AuthRequirement.Optional => false,
            AuthRequirement.Required => true,
            AuthRequirement.RequiredWithToken => true,
            _ => throw new ArgumentOutOfRangeException(nameof(authentication), authentication, null)
        };
    }
}
