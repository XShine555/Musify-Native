using Musify.Native.Core.Services.Appearance;

namespace Musify.Native.App
{
    public abstract record StartUpResult
    {
        public sealed record Started(AppComposition Composition, AppearanceTheme Theme) : StartUpResult;

        public sealed record Misconfigured(string Reason) : StartUpResult;
    }
}
