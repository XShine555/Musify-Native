using Microsoft.Extensions.Logging;
using Musify.Native.Core.Pages.Setup;

namespace Musify.Native.App
{
    public sealed class SetUpComposition : IDisposable
    {
        readonly ILoggerFactory _loggerFactory;

        SetUpComposition(ILoggerFactory loggerFactory, SetupViewModel viewModel)
        {
            _loggerFactory = loggerFactory;
            ViewModel = viewModel;
        }

        public SetupViewModel ViewModel { get; }

        public static SetUpComposition Create(StartUpResult.Misconfigured misconfigured)
        {
            var loggerFactory = LoggerFactory.Create(builder => builder.AddDebug());
            loggerFactory.CreateLogger<SetUpComposition>()
                .LogWarning("Musify is not configured: {Reason}", misconfigured.Reason);

            return new SetUpComposition(loggerFactory, new SetupViewModel(misconfigured.Reason));
        }

        public void Dispose() => _loggerFactory.Dispose();
    }
}
