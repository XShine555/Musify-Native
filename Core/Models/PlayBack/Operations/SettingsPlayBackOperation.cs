using Musify.Native.Core.Models.PlayBack.Settings;

namespace Musify.Native.Core.Models.PlayBack.Operations
{
    public sealed record SettingsPlayBackOperation(IReadOnlyList<PlayBackSetting> Changes) : PlayBackOperation;
}
