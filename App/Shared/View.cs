using Avalonia.Controls;

namespace Musify.Native.Shared
{
    public abstract class View<TViewModel> : UserControl where TViewModel : class
    {
        public TViewModel? ViewModel { get; private set; }

        protected override void OnDataContextChanged(EventArgs eventArgs)
        {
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
