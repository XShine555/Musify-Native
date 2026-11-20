using Avalonia.Controls;
using Musify.Native.App;
using Musify.Native.Core.Localization;

namespace Musify.Native.Shell
{
    public sealed class SetupWindow : Window
    {
        readonly SetUpComposition _composition;

        public SetupWindow(SetUpComposition composition)
        {
            _composition = composition;
            Title = UiText.Musify;
            Width = 720;
            Height = 420;
            MinWidth = 360;
            MinHeight = 300;
            Content = new SetupView(composition.ViewModel);
            Closed += OnClosed;
        }

        void OnClosed(object? sender, EventArgs eventArgs)
        {
            Closed -= OnClosed;
            _composition.Dispose();
        }
    }
}
