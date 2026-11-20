namespace Musify.Native.Core.ViewModels
{
    public interface ICollectionActions
    {
        Task OpenAsync(CollectionViewModel collection, CancellationToken cancellationToken);

        Task PlayAsync(CollectionViewModel collection, CancellationToken cancellationToken);
    }
}
