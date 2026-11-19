namespace Musify.Native.Core.Api.Contracts
{
    sealed record CreateTrackRequest(
        string Title,
        Guid PictureIntentId,
        Guid AudioIntentId,
        IReadOnlyList<string> Tags,
        bool IsExplicit);
}
