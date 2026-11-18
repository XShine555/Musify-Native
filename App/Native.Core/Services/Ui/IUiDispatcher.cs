namespace Native.Core.Services.Ui
{
    public interface IUiDispatcher
    {
        void Post(Action action);
    }
}
