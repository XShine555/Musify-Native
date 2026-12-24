using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Library
{
    public sealed class CollectionBrowser(
        CollectionTracksLoader tracks,
        ILibraryPlayBack playBack,
        PlayBackSources sources,
        SessionState session,
        INavigationService navigation,
        ILoadingScope loading,
        IErrorReporter errors) : ObservableObject, ICollectionActions
    {
        CollectionViewModel? _selected;

        public event Action<CollectionViewModel>? TracksChanged
        {
            add => tracks.TracksChanged += value;
            remove => tracks.TracksChanged -= value;
        }

        public CollectionViewModel? Selected
        {
            get => _selected;
            private set
            {
                if (SetProperty(ref _selected, value))
                    sources.ShowCollection(value);
            }
        }

        public void Select(CollectionViewModel? collection) => Selected = collection;

        public Task OpenAsync(CollectionViewModel collection, CancellationToken cancellationToken) =>
            RunAsync(lease => OpenAsync(collection, lease), cancellationToken);

        public async Task OpenAsync(CollectionViewModel collection, SessionLease lease)
        {
            lease.ThrowIfStale();
            Selected = collection;
            navigation.Navigate(new CollectionTarget(collection), recordHistory: true);
            errors.Clear();

            await LoadTracksAsync(collection, lease);
        }

        public async Task PlayAsync(CollectionViewModel collection, CancellationToken cancellationToken)
        {
            if (!session.IsSignedIn)
            {
                await PlayFirstTrackAsync(collection, cancellationToken);
                return;
            }

            var context = collection.ToPlayBackContext();
            if (context != null)
                await playBack.StartRemotePlayBackAsync(context, new BeginningPlayBackStart(), cancellationToken);
        }

        public Task ReloadSelectedAsync(CancellationToken cancellationToken)
        {
            var collection = Selected;

            return collection == null
                ? Task.CompletedTask
                : RunAsync(lease => LoadTracksAsync(collection, lease), cancellationToken);
        }

        public Task LoadTracksAsync(CollectionViewModel collection, SessionLease lease) =>
            tracks.LoadAsync(collection, lease);

        async Task PlayFirstTrackAsync(CollectionViewModel collection, CancellationToken cancellationToken)
        {
            await OpenAsync(collection, cancellationToken);

            var track = collection.Tracks.FirstOrDefault(item => item.CanPlay);
            if (track != null)
                await playBack.PlayTrackAsync(track, cancellationToken);
        }

        Task RunAsync(Func<SessionLease, Task> work, CancellationToken cancellationToken) =>
            loading.RunAsync(async token =>
            {
                using var lease = session.Capture(AuthRequirement.Optional, token);
                await work(lease);
            }, cancellationToken);
    }
}
