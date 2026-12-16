using Avalonia.Controls;

namespace Musify.Native.Shared
{
    public abstract class View<TViewModel> : UserControl where TViewModel : class
    {
        // Null only while no data context is assigned; a data context of another type is a composition error.
        public TViewModel? ViewModel { get; private set; }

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
