using Microsoft.Extensions.Logging;
using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Services
{
    // The collapsed sidebar is the only stored choice, so the presence of one marker file records it.
    public sealed class FileLayoutPreferences(string path, ILogger<FileLayoutPreferences> logger) : ILayoutPreferences
    {
        public bool IsSidebarCollapsed => File.Exists(path);

        public void SaveSidebarCollapsed(bool isCollapsed)
        {
            try
            {
                if (!isCollapsed)
                {
                    File.Delete(path);
                    return;
                }

                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                File.WriteAllBytes(path, []);
            }
            catch (IOException exception)
            {
                LogSaveFailure(exception);
            }
            catch (UnauthorizedAccessException exception)
            {
                LogSaveFailure(exception);
            }
        }

        // The sidebar still collapses; only the next start forgets it.
        void LogSaveFailure(Exception exception) =>
            logger.LogWarning(exception, "The sidebar preference could not be saved.");

        public static FileLayoutPreferences Create(ILoggerFactory loggerFactory) =>
            new FileLayoutPreferences(
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Musify",
                    "sidebar-collapsed"),
                loggerFactory.CreateLogger<FileLayoutPreferences>());
    }
}
