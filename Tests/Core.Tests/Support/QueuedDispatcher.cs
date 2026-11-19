using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class QueuedDispatcher : IUiDispatcher
    {
        readonly Queue<Action> _pending = new Queue<Action>();

        public int PendingCount => _pending.Count;

        public void Post(Action action) => _pending.Enqueue(action);

        /// <summary>Runs every queued action in order, the way the UI thread drains its work between frames.</summary>
        public void RunPending()
        {
            while (_pending.TryDequeue(out var action))
                action();
        }
    }
}
