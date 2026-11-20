using Avalonia.Controls;
using Musify.Native.Core.Services.Background;

namespace Musify.Native.Shared
{
    public abstract class View<TViewModel> : UserControl, IBackgroundTaskView where TViewModel : class
    {
        BackgroundWork? _backgroundTasks;

        // Null only while no data context is assigned; a data context of another type is a composition error.
        public TViewModel? ViewModel { get; private set; }

        // The shell attaches the app's background work before the view is shown, so every view owns its tasks.
        public void AttachBackgroundTasks(BackgroundWork backgroundTasks)
        {
            if (_backgroundTasks != null)
                throw new InvalidOperationException($"{GetType().Name} already has background tasks attached.");

            _backgroundTasks = backgroundTasks;
        }

        protected BackgroundWork BackgroundTasks =>
            _backgroundTasks ?? throw new InvalidOperationException($"{GetType().Name} has no background tasks attached.");

        protected override void OnDataContextChanged(EventArgs eventArgs)
        {
            // Resolved before the base call, so DataContextChanged subscribers already see the typed ViewModel.
            ViewModel = ResolveViewModel();
            base.OnDataContextChanged(eventArgs);
        }

        TViewModel? ResolveViewModel()
        {
            if (DataContext == null)
                return null;

            if (DataContext is not TViewModel viewModel)
                throw new InvalidOperationException(
                    $"{GetType().Name} expects a {typeof(TViewModel).Name} data context, but received {DataContext.GetType().Name}.");

            return viewModel;
        }
    }
}
