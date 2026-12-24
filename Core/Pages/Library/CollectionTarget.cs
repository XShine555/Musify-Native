using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Library
{
    public sealed record CollectionTarget(CollectionViewModel Collection) : NavigationTarget(NativeRoute.Collection)
    {
        Guid? Id => Collection.Playlist?.Id ?? Collection.Album?.Id ?? Collection.Mix?.Id;

        public bool Equals(CollectionTarget? other) =>
            other != null
            && Id == other.Id
            && (Id.HasValue || ReferenceEquals(Collection, other.Collection));

        public override int GetHashCode() => Id.GetHashCode();
    }
}
