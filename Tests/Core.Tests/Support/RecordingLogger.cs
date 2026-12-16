using Microsoft.Extensions.Logging;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class RecordingLogger<T> : ILogger<T>
    {
        public sealed record Entry(LogLevel Level, Exception? Exception, string Message);

        public List<Entry> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add(new Entry(logLevel, exception, formatter(state, exception)));
    }
}
