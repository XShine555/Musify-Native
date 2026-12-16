using Musify.Native.Core.Errors;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class RecordingErrorReporter : IErrorReporter
    {
        public event Action? ErrorChanged;

        public List<Exception> Reported { get; } = [];

        public List<string> Messages { get; } = [];

        public List<(Exception Exception, string Operation)> Recorded { get; } = [];

        public int ClearCount { get; private set; }

        public string ErrorMessage { get; private set; } = string.Empty;

        public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

        public void Report(Exception exception)
        {
            Reported.Add(exception);
            ErrorMessage = UserFacingError.Describe(exception);
            ErrorChanged?.Invoke();
        }

        public void ReportMessage(string message)
        {
            Messages.Add(message);
            ErrorMessage = message;
            ErrorChanged?.Invoke();
        }

        public void Clear()
        {
            ClearCount++;
            ErrorMessage = string.Empty;
            ErrorChanged?.Invoke();
        }

        public void Record(Exception exception, string operation) => Recorded.Add((exception, operation));
    }
}
