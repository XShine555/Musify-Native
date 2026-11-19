namespace Musify.Native.Core.Services.Ui
{
    public sealed class ImmediateUiDispatcher : IUiDispatcher
    {
        public void Post(Action action) => action();
    }
}
