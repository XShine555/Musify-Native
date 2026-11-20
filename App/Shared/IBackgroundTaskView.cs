using Musify.Native.Core.Services.Background;

namespace Musify.Native.Shared
{
    public interface IBackgroundTaskView
    {
        void AttachBackgroundTasks(BackgroundWork backgroundTasks);
    }
}
