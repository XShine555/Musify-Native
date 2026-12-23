using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack
{
    public sealed record PlayBackSource(PlayBackSourceKind Kind, IEnumerable<TrackViewModel> Tracks);
}
