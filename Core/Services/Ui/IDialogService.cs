namespace Musify.Native.Core.Services.Ui
{
    public interface IDialogService
    {
        Task<bool> ConfirmAsync(string message, CancellationToken cancellationToken);
    }
}
