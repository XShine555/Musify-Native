using Native.Core.Services;

namespace Native.Core.Tests.Support;

public sealed class QueuedDispatcher : IUiDispatcher
{
    private readonly Queue<Action> _pending = new();

    public int PendingCount => _pending.Count;

    public void Post(Action action) => _pending.Enqueue(action);
}
