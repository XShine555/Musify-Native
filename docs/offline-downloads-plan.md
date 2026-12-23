# Offline song downloads (planned, not implemented)

Status: design only. The response and artwork caches that this builds on exist (`Core/Services/Caching`). Audio is never cached automatically.

## Behavior

- The track context menu ("dropdown") gets a **Download** action for a song that is not on the device.
- When the song is already downloaded, the same slot shows **Remove download** instead.
- Offline (`ApiConnectivity.IsOffline`) and not downloaded: the song is **disabled** (cannot be played or queued). A downloaded song stays playable offline.
- Only explicit downloads are stored. No automatic audio cache.

## Pieces to build

1. **Download store** (`Core/Services/Downloads`): one folder per song under the app data directory, an index file listing downloaded track ids with the quality, size and date. Scoped by account, deleted on sign-out like the API cache.
2. **Downloader**: fetch the HLS manifest from `GetTrackStreamAsync`, download the manifest and every segment of the selected quality, rewrite the manifest to local relative paths, write atomically (temp folder, then move). Progress and cancel. Signed URLs expire, so request the stream URL right before downloading.
3. **Playback source**: `IPlayBackSourceProvider`/`PlayBackCoordinator` start the local manifest through `IMediaPlayBack.PlayAsync(Uri)` (a `file://` URI works for LibVLC; check ExoPlayer/MediaPlayer on Android). Offline playback uses the local-only queue (`LocalOnlyQueue`) because the remote queue needs the server.
4. **View model state**: `TrackViewModel` exposes `IsDownloaded`, `DownloadProgress`, `CanPlay` that accounts for offline; the menu commands `DownloadCommand` and `RemoveDownloadCommand` live next to the existing queue commands.
5. **UI**: new `UiText` strings, menu items in `MusicContextMenuController`, a disabled visual state for offline rows, and a storage section to see and clear downloads.
6. **Tests**: store, downloader (fake HTTP and file system), and the offline-disabled rules.

## Open points

- Which quality to download (follow the future quality setting; default to the middle one).
- Offline cold start while signed in now works through the offline session (last known user, no token) in `AuthenticationService`; downloads can rely on `IAccessTokenProvider.IsOfflineSession` and `ApiConnectivity.IsOffline`.
- Disk quota and what happens when the track is deleted or made private on the server (revalidate on connectivity).
