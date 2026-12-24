using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.ViewModels
{
    public sealed partial class GenreOptionViewModel(AvailableGenre source) : ObservableObject
    {
        public string Genre { get; } = source.Genre;

        public string DisplayName { get; } = GenreNames.DisplayName(source.Genre);

        [ObservableProperty]
        public partial bool IsAvailable { get; internal set; }

        [ObservableProperty]
        public partial bool IsMatch { get; internal set; } = true;

        internal bool IsCompatibleWith(string genre) => !source.IncompatibleWith.Contains(genre);
    }
}
