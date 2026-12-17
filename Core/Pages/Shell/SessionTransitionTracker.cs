namespace Musify.Native.Core.Pages.Shell
{
    public sealed class SessionTransitionTracker
    {
        readonly Lock _gate = new Lock();

        SessionTransition _current = SessionTransition.None;

        public SessionTransition Current
        {
            get
            {
                lock (_gate)
                    return _current;
            }
        }

        public bool IsOwnTransition => Current != SessionTransition.None;

        public IDisposable Begin(SessionTransition transition)
        {
            lock (_gate)
                _current = transition;

            return new Scope(this);
        }

        void End()
        {
            lock (_gate)
                _current = SessionTransition.None;
        }

        sealed class Scope(SessionTransitionTracker tracker) : IDisposable
        {
            public void Dispose() => tracker.End();
        }
    }
}
