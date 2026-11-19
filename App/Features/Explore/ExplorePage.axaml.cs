using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Musify.Native.Features.Explore
{
    public partial class ExplorePage : UserControl
    {
        public event Action<string>? GenreSelected;

        public ExplorePage()
        {
            InitializeComponent();
        }

        void OnGenreClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button button && button.Tag is string genre && !string.IsNullOrWhiteSpace(genre))
                GenreSelected?.Invoke(genre);
        }
    }
}
