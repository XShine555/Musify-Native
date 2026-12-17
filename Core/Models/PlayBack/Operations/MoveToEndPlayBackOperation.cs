namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record MoveToEndPlayBackOperation(Guid EntryId) : PlayBackOperation;
}
