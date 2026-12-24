namespace Musify.Native.Core.Services.Ui
{
    public sealed class SearchDebouncerFactory(TimeProvider time, IUiDispatcher dispatcher)
    {
        public SearchDebouncer Create(TimeSpan delay, Action refresh) =>
            new SearchDebouncer(time, dispatcher, delay, refresh);
    }
}
