using CommunityToolkit.Mvvm.ComponentModel;

namespace Musify.Native.Core.Shared
{
    public sealed class PendingLoad : ObservableObject
    {
        int _runningCount;

        public bool IsPending => _runningCount > 0;

        public IDisposable Begin(bool hasContent)
        {
            var scope = new Scope(this, isCounted: !hasContent);
            if (!hasContent && ++_runningCount == 1)
                OnPropertyChanged(nameof(IsPending));

            return scope;
        }

        void End()
        {
            if (--_runningCount == 0)
                OnPropertyChanged(nameof(IsPending));
        }

        sealed class Scope(PendingLoad owner, bool isCounted) : IDisposable
        {
            bool _isRunning = isCounted;

            public void Dispose()
            {
                if (!_isRunning)
                    return;

                _isRunning = false;
                owner.End();
            }
        }
    }
}
