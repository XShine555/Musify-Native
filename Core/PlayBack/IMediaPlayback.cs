using System;
using System.Threading;
using System.Threading.Tasks;

namespace Musify.Native.Core.PlayBack
{
    public interface IMediaPlayback : IDisposable
    {
        event Action<MediaPlaybackState>? StateChanged;

        event Action? Ended;

        Task PlayAsync(Uri streamUri, double previewDurationSeconds, CancellationToken cancellationToken);

        void Pause();

        void Resume();

        void Stop();

        void Seek(double positionSeconds);

        void SetVolume(double volume);
    }
}
