using Musify.Native.Core.Models.PlayBack;

namespace Musify.Native.Core.Pages.Queue
{
    public sealed record UpcomingSectionHeader(QueueViewModel Queue, PlayBackQueueSection Section, string Title)
    {
        public bool CanBeCleared => Section == PlayBackQueueSection.Manual;
    }
}
