using System.Text.Json;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Operations;

namespace Musify.Native.Core.PlayBack.Queues
{
    public static class ConflictedCommandPolicy
    {
        public static bool CanRetry(PlayBackOperation operation, PlayBackSnapshot? previous, PlayBackSnapshot? current)
        {
            if (operation is SetPlayingPlayBackOperation
                || operation is SeekPlayBackOperation
                || operation is SettingsPlayBackOperation)
                return true;

            if (operation is CheckpointPlayBackOperation || operation is EndedPlayBackOperation)
                return false;

            return previous != null && current != null && DescribeControls(previous) == DescribeControls(current);
        }

        static string DescribeControls(PlayBackSnapshot snapshot) =>
            JsonSerializer.Serialize(
                snapshot.State with { PositionSeconds = 0, UpdatedAt = null },
                PlayBackJsonContext.Default.PlayBackState);
    }
}
