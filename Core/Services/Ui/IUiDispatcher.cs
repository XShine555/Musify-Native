namespace Musify.Native.Core.Services.Ui
{
    public interface IUiDispatcher
    {
        void Post(Action action);
    }
}
