using System.Globalization;
using System.Text;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.Playlists;

namespace Musify.Native.Core.Pages.Admin
{
    // Mirrors the WebApp administration formatting, which always renders in en-US and UTC.
    public static class AdminFormat
    {
        const double BytesPerKilobyte = 1000;

        static readonly string[] _storageUnits = ["B", "KB", "MB", "GB", "TB"];

        static readonly CultureInfo _culture = CultureInfo.GetCultureInfo("en-US");

        static readonly CompositeFormat _songCount = CompositeFormat.Parse(UiText.AdminSongCountFormat);

        static readonly CompositeFormat _songCountSingular = CompositeFormat.Parse(UiText.AdminSongCountSingularFormat);

        static readonly CompositeFormat _edit = CompositeFormat.Parse(UiText.AdminEditFormat);

        static readonly CompositeFormat _delete = CompositeFormat.Parse(UiText.AdminDeleteFormat);

        static readonly CompositeFormat _play = CompositeFormat.Parse(UiText.AdminPlayFormat);

        static readonly CompositeFormat _open = CompositeFormat.Parse(UiText.AdminOpenFormat);

        public static string Count(int value) => value.ToString("N0", _culture);

        public static string SongCount(int count) =>
            string.Format(_culture, count == 1 ? _songCountSingular : _songCount, count);

        public static string EditLabel(string name) => string.Format(_culture, _edit, name);

        public static string DeleteLabel(string name) => string.Format(_culture, _delete, name);

        public static string PlayLabel(string name) => string.Format(_culture, _play, name);

        public static string OpenLabel(string name) => string.Format(_culture, _open, name);

        public static string Duration(double seconds)
        {
            var total = Math.Max(0, seconds);
            var minutes = (int)Math.Floor(total / 60);
            var remainder = (int)Math.Floor(total % 60);
            return string.Create(_culture, $"{minutes}:{remainder:00}");
        }

        public static string AddedDate(DateTime date) => ToUtc(date).ToString("MMM d, yyyy", _culture);

        public static string ActivityDate(DateTime date) => ToUtc(date).ToString("MMM d, yyyy, HH:mm", _culture);

        public static string StorageSize(long bytes)
        {
            var unitIndex = 0;
            var size = (double)Math.Max(bytes, 0);
            while (size >= BytesPerKilobyte && unitIndex < _storageUnits.Length - 1)
            {
                size /= BytesPerKilobyte;
                unitIndex++;
            }

            var format = unitIndex == 0 || size >= 100 ? "0" : "0.0";
            return $"{size.ToString(format, _culture)} {_storageUnits[unitIndex]}";
        }

        public static string PublicationStatus(bool isPublished) => isPublished ? UiText.Published : UiText.Draft;

        public static string Visibility(PlaylistVisibility visibility) =>
            visibility == PlaylistVisibility.Public ? UiText.Public : UiText.Private;

        public static string Role(UserRole role) => role == UserRole.Administrator ? UiText.Administrator : UiText.Listener;

        // Unknown resources are not shown, as in the WebApp.
        public static string? Change(AdminResourceKind kind, AdminChange change)
        {
            var resource = kind switch
            {
                AdminResourceKind.Track => UiText.Song,
                AdminResourceKind.PlayList => UiText.Playlist,
                AdminResourceKind.Album => UiText.Album,
                _ => null
            };
            if (resource == null)
                return null;

            var verb = change switch
            {
                AdminChange.Updated => UiText.AdminChangeUpdated,
                AdminChange.Deleted => UiText.AdminChangeDeleted,
                AdminChange.OwnerTransferred => UiText.AdminChangeOwnerTransferred,
                AdminChange.CoAuthorRemoved => UiText.AdminChangeCoAuthorRemoved,
                _ => UiText.AdminChangeChanged
            };
            return $"{resource} {verb}";
        }

        static DateTime ToUtc(DateTime date) => date.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(date, DateTimeKind.Utc)
            : date.ToUniversalTime();
    }
}
