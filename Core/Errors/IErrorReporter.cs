namespace Musify.Native.Core.Errors
{
    // The one place a failure becomes a message the user sees. Reporting an exception also logs it.
    public interface IErrorReporter
    {
        event Action? ErrorChanged;

        string ErrorMessage { get; }

        bool HasError { get; }

        void Report(Exception exception);

        // For text the engine already worded, such as a decoder failure.
        void ReportMessage(string message);

        void Clear();

        // Logs a failure that the caller shows to the user itself, next to the control that failed.
        void Record(Exception exception, string operation);
    }
}
