namespace Musify.Native.Services.Artwork
{
    public interface ICoverPickerTarget
    {
        void ShowCover(PickedCover cover);

        void ClearCover();

        void ShowCoverError(string message);
    }
}
