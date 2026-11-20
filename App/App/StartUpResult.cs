namespace Musify.Native.App
{
    public abstract record StartUpResult
    {
        public sealed record Started(AppComposition Composition) : StartUpResult;

        public sealed record Misconfigured(string Reason) : StartUpResult;
    }
}
