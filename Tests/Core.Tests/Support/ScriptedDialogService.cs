using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class ScriptedDialogService(bool isConfirmed) : IDialogService
    {
        public List<string> Questions { get; } = [];

        public Task<bool> ConfirmAsync(string message, CancellationToken cancellationToken)
        {
            Questions.Add(message);

            return Task.FromResult(isConfirmed);
        }
    }
}
