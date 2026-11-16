namespace Native.Core.Services;

public interface IUiDispatcher
{
    void Post(Action action);
}
