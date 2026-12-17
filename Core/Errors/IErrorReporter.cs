namespace Musify.Native.Core.Errors
{
    public interface IErrorReporter
    {
        event Action? ErrorChanged;

        string ErrorMessage { get; }

        bool HasError { get; }

        void Report(Exception exception);

        void ReportMessage(string message);

        void Clear();

        void Record(Exception exception, string operation);
    }
}
