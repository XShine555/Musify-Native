using System.Collections.Concurrent;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.Services.Logging
{
    public sealed class LogFile : IDisposable
    {
        const int MaximumPendingEntries = 1024;

        static readonly TimeSpan _shutdownTimeout = TimeSpan.FromSeconds(1);

        readonly string _path;

        readonly long _maximumBytes;

        readonly BlockingCollection<string> _entries = new BlockingCollection<string>(MaximumPendingEntries);

        readonly Thread _writer;

        public LogFile(string path, long maximumBytes)
        {
            _path = path;
            _maximumBytes = maximumBytes;
            _writer = new Thread(WriteEntries) { IsBackground = true, Name = "Musify log" };
            _writer.Start();
        }

        public static string PreviousPathOf(string path) => path + ".1";

        public void Write(string entry)
        {
            if (!_entries.IsAddingCompleted)
                _entries.TryAdd(entry);
        }

        public void Dispose()
        {
            if (_entries.IsAddingCompleted)
                return;

            _entries.CompleteAdding();
            if (_writer.Join(_shutdownTimeout))
                _entries.Dispose();
        }

        void WriteEntries()
        {
            foreach (var entry in _entries.GetConsumingEnumerable())
            {
                try
                {
                    Append(entry);
                }
                catch (Exception exception) when (exception.IsFileAccessFailure())
                {
                    return;
                }
            }
        }

        void Append(string entry)
        {
            var directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var file = new FileInfo(_path);
            if (file.Exists && file.Length >= _maximumBytes)
                file.MoveTo(PreviousPathOf(_path), overwrite: true);

            File.AppendAllText(_path, entry + Environment.NewLine);
        }
    }
}
