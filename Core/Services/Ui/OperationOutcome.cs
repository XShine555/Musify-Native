namespace Musify.Native.Core.Services.Ui
{
    public sealed record OperationOutcome
    {
        OperationOutcome(bool isSuccess, Exception? error)
        {
            IsSuccess = isSuccess;
            Error = error;
        }

        public static OperationOutcome Succeeded { get; } = new OperationOutcome(isSuccess: true, error: null);

        public static OperationOutcome Cancelled { get; } = new OperationOutcome(isSuccess: false, error: null);

        public bool IsSuccess { get; }

        public Exception? Error { get; }

        public static OperationOutcome Failed(Exception error) => new OperationOutcome(isSuccess: false, error);
    }
}
