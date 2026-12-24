using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Musify.Native.Core.Services.Logging
{
    public sealed class FileLoggerProvider(LogFile file, TimeProvider time) : ILoggerProvider
    {
        readonly ConcurrentDictionary<string, FileLogger> _loggers = new ConcurrentDictionary<string, FileLogger>();

        public ILogger CreateLogger(string categoryName) =>
            _loggers.GetOrAdd(categoryName, category => new FileLogger(category, file, time));

        public void Dispose() => file.Dispose();
    }
}
