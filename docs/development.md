# Run, build and verify

Run from the repository root with the .NET 10 SDK.

```powershell
dotnet run --project App/App.csproj -f net10.0
dotnet build App/App.csproj -f net10.0
dotnet build App/App.csproj -f net10.0-android -p:AndroidSdkDirectory=../../../.tools/android-sdk -p:JavaSdkDirectory=../../../.tools/jdk-21
dotnet test Tests/Core.Tests/Core.Tests.csproj
dotnet format whitespace App/App.csproj --verify-no-changes --include <touched files>
dotnet run --project Tests/VisualTests/VisualTests.csproj -f net10.0 -- .artifacts/native-review
```

- Add `-p:RuntimeIdentifier=android-arm64` to the Android build when no device is attached, so it does not query ADB. It needs the Android SDK and JDK 21.
- `dotnet format` checks the touched files against their project; the repository is not yet clean as a whole. Use `dotnet format style` with the same arguments for style rules.
- A signed development APK: build with `-t:SignAndroidPackage -p:EmbedAssembliesIntoApk=true`. A build does not verify playback, browser authentication, device lifecycle or release signing on a device.
- Desktop audio uses LibVLC (Windows binaries are packaged; Linux and macOS need their runtime). Android uses Media3: `AndroidMediaPlayBack` plays with ExoPlayer, and `MusifyMediaService` shows the session of `MediaSessionPlayer`, which mirrors the state of Musify and never the engine. The composition belongs to the application, so playback survives the activity.
- `Player.Listener` methods must all be implemented in C# (`PlayerListener`): the default Java methods are not callable while the minimum version is Android 6.
- On an x86_64 emulator, a Debug package with embedded assemblies needs `-p:AndroidEnableAssemblyCompression=false`; without it the .NET runtime crashes on launch.

## Tests

`Core.Tests` cover view models and playback without a window: the in-memory API, the playback coordinator with a scripted remote queue, library and session state, uploads and editors. They contact no real service.

## Visual harness

`Tests/VisualTests` renders the real views headlessly (Avalonia's renderer, no window) and writes PNG captures and layout JSON to the output directory given as the first argument. Check the console for `FAIL` lines. Captures are review artifacts, not a production data mode; keep them and private snapshots in ignored artifact folders.

The default run captures every route at 390, 768, 1025, 1200 and 1360 px (95 PNG and 95 JSON files). A mode after the output directory runs one area:

| Mode | Checks |
| --- | --- |
| `<width> <state>` | One capture at that width and state |
| `text-colors`, `text-raster` | Text color and rasterization |
| `interactions` | Pointer and keyboard focus, text input, dropdowns, search debounce |
| `window` | Desktop window routing, transitions, caption controls, dark and light |
| `icons` | Icon atlas and player icon states |
| `scroll-extent <state>`, `compact-hover`, `progress-track` | Scroll extents, hover states, range tracks |
| `skeletons` | Every loading skeleton, captured while its data is held back, at 390 and 1200 px |
| `now-playing` | The full-screen player at 390, 768 and 1360 px |
| `queue` | The queue panel at every width, its sections, reordering across sections and the autoplay switch |
| `pages`, `editors`, `lists`, `catalog`, `states` | Navigation, dialogs, editors, long lists, search, errors |
| `virtualization` | Realized row containers of the long track lists with 500 rows, at the top and mid-scroll |
| `album-parity`, `album-context`, `library-profile`, `music-geometry` | Layout parity and geometry |
| `profile`, `collections`, `upload` | Profile, collection detail, upload flows |
| `live` | Read-only replay of a private snapshot at `.artifacts/page-audit/api-snapshot.json`; rejects mutations |

- Fixture mutations stay inside the in-process HTTP handler.
- The harness also checks remote queue conflicts, timeout retries, account changes, device ownership and paused-session restoration. It does not validate a live OIDC registration, object-storage uploads or HLS playback; check those with the configured services on a target device before release.
- `node Tests/VisualTests/scripts/icon-source-check.cjs` compares the packaged icon paths with the Iconify modules the local WebApp imports (`--write` regenerates the map). It is a developer-only check.
- Native packages static DM Sans weights and local Iconify geometry, with licenses under `App/Assets`. Only the dark theme is active.

## Playback trace

`TracingMediaPlayBack` (App/PlayBack) wraps the media engine when the `Musify.Native.PlayBack.TracingMediaPlayBack` category logs at Debug level. Debug builds enable it. It logs two `PlayBack trace:` lines for pause and resume: when the command is sent to the engine, and how long the engine took to flip its state flag. The sound can play on briefly after the flag changes, until the audio output buffer drains. The trace does not measure the wait before the command reaches the engine, so a slow button in a signed-in session may still be waiting on the remote queue round trip rather than on libvlc.
