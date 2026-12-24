namespace Musify.Native.Services
{
    public static class AppDataPaths
    {
        static readonly string _root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Musify");

        public static string SidebarState => Path.Combine(_root, "sidebar-collapsed");

        public static string AudioPreferences => Path.Combine(_root, "audio-preferences.json");

        public static string DeviceId => Path.Combine(_root, "device-id.txt");

        public static string Session => Path.Combine(_root, "session.bin");

        public static string LastUser => Path.Combine(_root, "session", "last-user.json");

        public static string Log => Path.Combine(_root, "logs", "musify.log");

        public static string ApiCache => Path.Combine(_root, "cache", "api");

        public static string ArtworkCache => Path.Combine(_root, "cache", "artwork");
    }
}
