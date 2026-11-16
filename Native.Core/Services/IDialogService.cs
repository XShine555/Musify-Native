namespace Native.Core.Services;

public interface IDialogService
{
    Task<bool> ConfirmAsync(string message, CancellationToken cancellationToken = default);
}
