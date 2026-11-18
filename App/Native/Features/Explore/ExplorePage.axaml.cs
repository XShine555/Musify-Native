using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Native.Features.Explore
{
    public partial class ExplorePage : UserControl
    {
        public event Action<string>? GenreSelected;

        public ExplorePage()
        {
            InitializeComponent();
        }

        private void OnGenreClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button { Tag: string genre } && !string.IsNullOrWhiteSpace(genre))
                GenreSelected?.Invoke(genre);
        }
    }
}
