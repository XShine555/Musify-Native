using Musify.Native.Core.Models.Playback.Settings;

namespace Musify.Native.Core.Models.Playback.Operations
{
    public sealed record SettingsPlaybackOperation(IReadOnlyList<PlaybackSetting> Changes) : PlaybackOperation;
}
