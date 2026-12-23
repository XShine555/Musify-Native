using System.Collections.ObjectModel;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.ViewModels
{
    public static class TrackListSearch
    {
        public static void ShowMatches(
            this ObservableCollection<TrackViewModel> displayed,
            IEnumerable<TrackViewModel> tracks,
            string searchText)
        {
            var query = searchText.Trim();
            displayed.Reconcile(tracks.Where(track => Matches(track, query)).ToArray());

            for (var index = 0; index < displayed.Count; index++)
                displayed[index].RowNumber = index + 1;
        }

        static bool Matches(TrackViewModel track, string query) =>
            query.Length == 0
            || $"{track.Title} {track.ArtistName}".Contains(query, StringComparison.OrdinalIgnoreCase);
    }
}
