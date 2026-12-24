using System.Globalization;
using Microsoft.Extensions.Logging;

namespace Musify.Native.Core.Services.Logging
{
    public sealed class FileLogger(string category, LogFile file, TimeProvider time) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None && logLevel >= LogLevel.Information;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;

            var writtenAt = time.GetUtcNow().ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
            var entry = $"{writtenAt}Z [{logLevel}] {category}: {formatter(state, exception)}";
            file.Write(LogRedactor.Redact(exception == null ? entry : entry + Environment.NewLine + exception));
        }
    }
}
