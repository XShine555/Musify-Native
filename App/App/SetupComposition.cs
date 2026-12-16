using Microsoft.Extensions.Logging;
using Musify.Native.Core.Pages.Setup;

namespace Musify.Native.App
{
    public sealed class SetupComposition : IDisposable
    {
        readonly ILoggerFactory _loggerFactory;

        SetupComposition(ILoggerFactory loggerFactory, SetupViewModel viewModel)
        {
            _loggerFactory = loggerFactory;
            ViewModel = viewModel;
        }

        public SetupViewModel ViewModel { get; }

        public static SetupComposition Create(StartupResult.Misconfigured misconfigured)
        {
            var loggerFactory = LoggerFactory.Create(builder => builder.AddDebug());
            loggerFactory.CreateLogger<SetupComposition>()
                .LogWarning("Musify is not configured: {Reason}", misconfigured.Reason);

            return new SetupComposition(loggerFactory, new SetupViewModel(misconfigured.Reason));
        }

        public void Dispose() => _loggerFactory.Dispose();
    }
}
