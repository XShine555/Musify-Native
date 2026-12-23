using Microsoft.Extensions.Logging;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Shared;

namespace Musify.Native.Services
{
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
            catch (Exception exception) when (exception.IsFileAccessFailure())
            {
                logger.LogWarning(exception, "The sidebar preference could not be saved.");
            }
        }

        public static FileLayoutPreferences Create(ILoggerFactory loggerFactory) =>
            new FileLayoutPreferences(
                AppDataPaths.SidebarState,
                loggerFactory.CreateLogger<FileLayoutPreferences>());
    }
}
