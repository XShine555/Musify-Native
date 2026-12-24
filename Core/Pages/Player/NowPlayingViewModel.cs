using Musify.Native.Core.Pages.Queue;
using Musify.Native.Core.Pages.Shell;

namespace Musify.Native.Core.Pages.Player
{
    public sealed class NowPlayingViewModel(PlayerViewModel player, QueueViewModel queue, AccountViewModel account)
    {
        public PlayerViewModel Player { get; } = player;

        public QueueViewModel Queue { get; } = queue;

        public AccountViewModel Account { get; } = account;
    }
}
