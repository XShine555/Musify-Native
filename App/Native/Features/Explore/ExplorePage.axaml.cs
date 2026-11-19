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

        void OnGenreClicked(object? sender, RoutedEventArgs eventArgs)
        {
            var genre = (sender as Button)?.Tag as string;
            if (!string.IsNullOrWhiteSpace(genre))
                GenreSelected?.Invoke(genre);
        }
    }
}
