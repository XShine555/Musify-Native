using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Starts;

namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record StartPlayBackOperation(
        PlayBackContext Context,
        PlayBackStart Start,
        bool Shuffle = false) : PlayBackOperation;
}
