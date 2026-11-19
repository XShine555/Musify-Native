using Avalonia.Controls;
using Native.Core.Services.Ui;
using Native.Shared.Components;

namespace Native.Shell.Services
{
    public sealed class AvaloniaDialogService : IDialogService, IDisposable
    {
        readonly object _sync = new object();

        readonly ContentControl _host;

        readonly IUiDispatcher _dispatcher;

        readonly Action<bool> _setBackgroundState;

        ConfirmationRequest? _active;

        bool _disposed;

        public AvaloniaDialogService(ContentControl host, IUiDispatcher dispatcher, Action<bool> setBackgroundState)
        {
            _host = host;
            _dispatcher = dispatcher;
            _setBackgroundState = setBackgroundState;
        }

        public Task<bool> ConfirmAsync(string message, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromResult(false);

            ConfirmationRequest request;
            lock (_sync)
            {
                if (_disposed || _active != null || _host.Content != null)
                    return Task.FromResult(false);

                var panel = new ConfirmationPanel { Message = message };
                request = new ConfirmationRequest(panel);
                request.ConfirmedHandler = (_, _) => Finish(request, confirmed: true);
                request.CancelledHandler = (_, _) => Finish(request, confirmed: false);
                request.OnCleaned = () =>
                {
                    lock (_sync)
                    {
                        if (ReferenceEquals(_active, request))
                            _active = null;
                        if (ReferenceEquals(_host.Content, panel))
                        {
                            _host.Content = null;
                            _host.IsVisible = false;
                        }

                        _setBackgroundState(false);
                    }
                };

                _active = request;
                panel.Confirmed += request.ConfirmedHandler;
                panel.Cancelled += request.CancelledHandler;
                _host.Content = panel;
                _host.IsVisible = true;
                _setBackgroundState(true);
                panel.IsOpen = true;
            }

            if (cancellationToken.CanBeCanceled)
            {
                var registration = cancellationToken.Register(() =>
                {
                    request.Resolve(confirmed: false);

                    try
                    {
                        _dispatcher.Post(request.Cleanup);
                    }
                    catch (Exception error)
                        when ((error as InvalidOperationException) != null || (error as ObjectDisposedException) != null)
                    {
                        request.Abandon();
                        Forget(request);
                    }
                });

                request.SetRegistration(registration);
            }

#pragma warning disable VSTHRD003 // The request completes this task from its own panel and cancellation callbacks.
            return request.Result.Task;
#pragma warning restore VSTHRD003
        }

        public void Dispose()
        {
            ConfirmationRequest? request;
            lock (_sync)
            {
                if (_disposed)
                    return;

                _disposed = true;
                request = _active;
            }

            if (request == null)
                return;

            request.Resolve(confirmed: false);

            try
            {
                _dispatcher.Post(request.Cleanup);
            }
            catch (Exception error)
                when ((error as InvalidOperationException) != null || (error as ObjectDisposedException) != null)
            {
                request.Abandon();
                Forget(request);
            }
        }

        void Finish(ConfirmationRequest request, bool confirmed)
        {
            lock (_sync)
                request.Resolve(confirmed && !_disposed);
            request.Cleanup();
        }

        void Forget(ConfirmationRequest request)
        {
            lock (_sync)
                if (ReferenceEquals(_active, request))
                    _active = null;
        }

        sealed class ConfirmationRequest(ConfirmationPanel panel)
        {
            int _resolved;

            int _cleaned;

            int _released;

            CancellationTokenRegistration _registration;

            bool _hasRegistration;

            public ConfirmationPanel Panel { get; } = panel;

            public TaskCompletionSource<bool> Result { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public EventHandler? ConfirmedHandler { get; set; }

            public EventHandler? CancelledHandler { get; set; }

            public Action? OnCleaned { get; set; }

            public void SetRegistration(CancellationTokenRegistration registration)
            {
                _registration = registration;
                _hasRegistration = true;
                if (Volatile.Read(ref _resolved) != 0)
                    registration.Dispose();
            }

            public void Resolve(bool confirmed)
            {
                if (Interlocked.Exchange(ref _resolved, 1) == 0)
                    Result.TrySetResult(confirmed);
            }

            public void Cleanup()
            {
                if (Interlocked.Exchange(ref _cleaned, 1) != 0)
                    return;

                ReleaseHandlersAndRegistration();
                Panel.IsOpen = false;
                OnCleaned?.Invoke();
                OnCleaned = null;
            }

            public void Abandon()
            {
                if (Interlocked.Exchange(ref _cleaned, 1) != 0)
                    return;

                ReleaseHandlersAndRegistration();
                OnCleaned = null;
            }

            void ReleaseHandlersAndRegistration()
            {
                if (Interlocked.Exchange(ref _released, 1) != 0)
                    return;

                if (ConfirmedHandler != null)
                    Panel.Confirmed -= ConfirmedHandler;
                if (CancelledHandler != null)
                    Panel.Cancelled -= CancelledHandler;
                ConfirmedHandler = null;
                CancelledHandler = null;

                if (_hasRegistration)
                    _registration.Dispose();
            }
        }
    }
}
