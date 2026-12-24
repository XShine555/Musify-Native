using Android.OS;
using AndroidX.Media3.Common;
using Google.Common.Util.Concurrent;
using Musify.Native.Core.PlayBack.MediaSession;
using Command = AndroidX.Media3.Common.BasePlayer.InterfaceConsts;

namespace Musify.Native.Platforms.Android
{
    public sealed class MediaSessionPlayer(Looper looper) : SimpleBasePlayer(looper)
    {
        MediaSessionState? _state;

        byte[]? _artwork;

        long _shownAtMilliseconds;

        public event Action? PlayRequested;

        public event Action? PauseRequested;

        public event Action? NextRequested;

        public event Action? PreviousRequested;

        public event Action<double>? SeekRequested;

        public void Show(MediaSessionState state, byte[] artwork)
        {
            _state = state;
            _artwork = artwork;
            _shownAtMilliseconds = SystemClock.ElapsedRealtime();
            InvalidateState();
        }

        public void Clear()
        {
            _state = null;
            _artwork = null;
            InvalidateState();
        }

        protected override State GetState()
        {
            var state = _state;
            var builder = new State.Builder();
            builder.SetAvailableCommands(BuildCommands(state));

            if (state == null)
                builder.SetPlaybackState(Command.StateIdle);
            else
                Describe(builder, state);

            return builder.Build() ?? throw new InvalidOperationException("The player state could not be built.");
        }

        protected override IListenableFuture HandleSetPlayWhenReady(bool playWhenReady)
        {
            if (playWhenReady)
                PlayRequested?.Invoke();
            else
                PauseRequested?.Invoke();

            return new CompletedFuture();
        }

        protected override IListenableFuture HandleStop()
        {
            PauseRequested?.Invoke();

            return new CompletedFuture();
        }

        protected override IListenableFuture HandleSeek(int mediaItemIndex, long positionMs, int seekCommand)
        {
            if (seekCommand == Command.CommandSeekToNext || seekCommand == Command.CommandSeekToNextMediaItem)
                NextRequested?.Invoke();
            else if (seekCommand == Command.CommandSeekToPrevious || seekCommand == Command.CommandSeekToPreviousMediaItem)
                PreviousRequested?.Invoke();
            else if (positionMs != C.TimeUnset)
                SeekRequested?.Invoke(positionMs / 1000d);

            return new CompletedFuture();
        }

        protected override IListenableFuture HandleRelease() => new CompletedFuture();

        void Describe(State.Builder builder, MediaSessionState state)
        {
            var track = new MediaItemData.Builder(TrackKey(state));
            track.SetMediaItem(new MediaItem.Builder().SetMediaId(TrackKey(state))?.Build());
            track.SetMediaMetadata(BuildMetadata(state));
            track.SetDurationUs((long)(state.DurationSeconds * 1_000_000));
            track.SetIsSeekable(state.CanSeek);

            builder.SetPlaylist([track.Build() ?? throw new InvalidOperationException("The track could not be described.")]);
            builder.SetCurrentMediaItemIndex(0);
            builder.SetPlaybackState(Command.StateReady);
            builder.SetPlayWhenReady(state.IsPlaying, Command.PlayWhenReadyChangeReasonUserRequest);
            builder.SetContentPositionMs(CurrentPositionMilliseconds(state));
        }

        long CurrentPositionMilliseconds(MediaSessionState state)
        {
            var positionMilliseconds = (long)(state.PositionSeconds * 1000);
            if (state.IsPlaying)
                positionMilliseconds += SystemClock.ElapsedRealtime() - _shownAtMilliseconds;

            var durationMilliseconds = (long)(state.DurationSeconds * 1000);

            return durationMilliseconds > 0 ? Math.Min(positionMilliseconds, durationMilliseconds) : positionMilliseconds;
        }

        MediaMetadata? BuildMetadata(MediaSessionState state)
        {
            var builder = new MediaMetadata.Builder();
            builder.SetTitle(state.Title);
            builder.SetArtist(state.Artist);
            builder.SetArtworkData(_artwork, Java.Lang.Integer.ValueOf(MediaMetadata.PictureTypeFrontCover));

            return builder.Build();
        }

        static string TrackKey(MediaSessionState state) => $"{state.Title}\n{state.Artist}\n{state.CoverAddress}";

        static PlayerCommands? BuildCommands(MediaSessionState? state)
        {
            var commands = new PlayerCommands.Builder();
            commands.AddAll(
                Command.CommandPlayPause,
                Command.CommandStop,
                Command.CommandRelease,
                Command.CommandGetCurrentMediaItem,
                Command.CommandGetTimeline,
                Command.CommandGetMetadata);

            if (state?.CanSeek == true)
                commands.Add(Command.CommandSeekInCurrentMediaItem);
            if (state?.CanGoNext == true)
                commands.AddAll(Command.CommandSeekToNext, Command.CommandSeekToNextMediaItem);
            if (state?.CanGoPrevious == true)
                commands.AddAll(Command.CommandSeekToPrevious, Command.CommandSeekToPreviousMediaItem);

            return commands.Build();
        }
    }
}
