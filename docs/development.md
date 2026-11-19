# Run, build and verify

Run the following commands from the repository root with the .NET 10 SDK installed:

```powershell
dotnet run --project App/App.csproj -f net10.0
dotnet build App/App.csproj -f net10.0
dotnet build App/App.csproj -f net10.0-android -p:AndroidSdkDirectory=../../../.tools/android-sdk -p:JavaSdkDirectory=../../../.tools/jdk-21
dotnet test Tests/Core.Tests/Core.Tests.csproj
dotnet format whitespace App/App.csproj --verify-no-changes --include <touched files>
dotnet run --project Tests/VisualTests/VisualTests.csproj -f net10.0 -- .artifacts/native-review
```

Add `-p:RuntimeIdentifier=android-arm64` to the Android build when no device is attached, so the build does not query ADB. The `dotnet format` line checks one or more touched files against the project that owns them; the repository is not yet clean repo-wide. Use `dotnet format style` with the same arguments for the style rules.

The test project covers view models and playback without a window: the in-memory Musify API, the playback coordinator with a scripted remote queue, the library and session state, the upload batch, and the editors. It runs as `dotnet test`, and it does not contact a real service.

## Visual harness modes

`Tests/VisualTests` writes PNG captures and layout JSON to the output directory given as its first argument. The modes come after that argument:

| Command after the output directory | What it writes or checks |
| --- | --- |
| *(none)* | Default parity captures at 390, 768, 1025, 1200 and 1360 px: the anonymous and empty states and each filled route. This is 95 PNG files and 95 JSON files. |
| `<width> <state>` | A single capture at that width for one visual state, such as `390 Empty`. |
| `text-colors`, `text-raster` | Text color and rasterization checks. |
| `interactions` | Pointer and keyboard focus, text replacement, multiline editing, dropdowns, and the search debounce. |
| `window` | Desktop window routing and transitions with dark and light captures. |
| `icons` | The icon atlas and the player icon state changes. |
| `scroll-extent <state>`, `compact-hover`, `progress-track` | Scroll extents, compact hover states, and playback range tracks. |
| `now-playing` | The full-screen now-playing view at 390, 768 and 1360 px. |
| `pages`, `editors`, `lists`, `catalog`, `states` | Navigation, dialogs, editors, long lists, search and error states. |
| `album-parity`, `album-context`, `library-profile`, `music-geometry` | Album and library layout parity and geometry. |
| `profile`, `collections`, `upload` | Profile, collection detail, and upload layouts and flows. |
| `live` | Read-only replay of a private snapshot at `.artifacts/page-audit/api-snapshot.json`. It needs an explicitly authorized local snapshot and rejects mutation requests. |

Example: `dotnet run --project Tests/VisualTests/VisualTests.csproj -f net10.0 -- .artifacts/native-review interactions`. Check the console output for `FAIL` lines. Captures are review artifacts for the headless renderer, not a production data mode. Keep private snapshots and captures in ignored artifact folders.

The contract harness checks API payloads, optional authentication, mutation authorization, listening progress, and asynchronous account/playback isolation using in-process test doubles. The visual harness renders the real views at 390, 768, 1200, and 1360 pixels wide with Avalonia's headless renderer; it neither opens a window nor controls the desktop. It also exercises dialog navigation and pointer input on playback ranges. Its PNGs and layout JSON files are review artifacts, not a production data mode.

Native packages static DM Sans weights and local Iconify geometry matching the WebApp assets, with their licenses under `App/Assets`. The dark theme is the only active theme, matching the WebApp default; theme switching is intentionally disabled for now. Fonts and icons have no WebApp runtime dependency.

`node Tests/VisualTests/scripts/icon-source-check.cjs` compares packaged icon paths with the exact Iconify modules imported by the local WebApp reference. `--write` regenerates the asset map, including runtime-selected variants. This is a developer-only check; Native runtime uses its own packaged assets. SVG fill rules and path-centered artwork transforms are preserved. `dotnet run --project Tests/VisualTests/VisualTests.csproj -f net10.0 -- .artifacts/native-review icons` renders the icon atlas and checks player icon state changes.

Control interaction checks can be run with `dotnet run --project Tests/VisualTests/VisualTests.csproj -f net10.0 -- .artifacts/native-review interactions`. They exercise pointer and keyboard focus, text replacement, accented and non-Latin input, multiline editing, button states, dropdown selection, and the search debounce. Input and select themes derive from Fluent so native editing and accessibility behavior remain available; their visual states follow the WebApp controls.

The `pages` harness mode checks navigation, playlist dialogs, album/song editor cancellation, upload navigation, and search using pointer events at phone, narrow desktop and full desktop sizes, including a short desktop window. The `live` mode renders read-only replays from an explicitly authorized local `.artifacts/page-audit/api-snapshot.json`; it rejects mutation requests. Private snapshots and rendered captures belong in ignored artifact directories, never in source control. A failed private-library endpoint preserves the other loaded sections and reports the failure instead of leaving the entire library empty.

Additional visual harness modes are `catalog`, `lists`, `editors`, and `states`. They exercise pointer and keyboard navigation, music status/text filters, long lists and galleries, short windows with the player, inline song editing across desktop/phone resizing and filtering, fixture save failures and success, local upload draft editing, album selection/cancellation, empty results, delayed requests, and error recovery. Run them with the same output-directory argument as `pages`. Fixture mutations stay inside the in-process HTTP handler. Desktop Music edits use an inline row; compact Music edits use the full-screen editor and retain the same unsaved draft across layout changes. Collection details scroll their full content so the header cannot prevent reaching the final song in a short window.

The `profile`, `collections`, and `upload` modes additionally cover the created-songs preview and full-list/back flow, visitor follow actions, inline playlist name/description editing, and dense upload rows. Failed upload drafts can be removed locally through confirmation while remaining ineligible for automatic resubmission.

Desktop windows wider than 1024 px retain the web's 94 px header, including its greeting, search and account styling, with caption controls appended on the right in the same row. Narrow windows retain a separate 32 px caption above the compact layout. The OS retains the resize frame; Avalonia's non-client roles identify drag areas and caption buttons, with explicit client-area roles for search and account controls. `dotnet run --project Tests/VisualTests/VisualTests.csproj -f net10.0 -- .artifacts/native-review window` checks alignment, typing, sign-in routing, responsive transitions, minimize/maximize/restore, and shutdown cleanup with headless dark/light captures. Native OS dragging, snap previews, and multi-monitor resizing require a desktop session to validate.

Selecting the player cover opens the full-screen Now playing view, matching the web's `/now-playing` route: artwork and metadata on wide windows, plus seek bar, transport controls and the up-next list at 1024 px and below. Escape or the back button closes it. `dotnet run --project Tests/VisualTests/VisualTests.csproj -f net10.0 -- .artifacts/native-review now-playing` renders it at 390, 768 and 1360 px.

The harness also checks remote queue conflicts, timeout retries, account changes, device ownership, and paused-session restoration. These checks do not validate a live OIDC registration, object-storage uploads, or HLS playback against a deployment. Run those checks with the configured services and a target device before release.

Uploads support multiple selected audio files, per-file covers, genres and explicit-content settings, and a full-screen review/editor on compact displays. Genre options and incompatibilities come from the API. Only complete drafts are submitted, sequentially; a failure stops the batch and completed or uncertain requests are never resent automatically. Check the music library before replacing a failed draft after a lost connection. Editing an existing song preserves its explicit-content value because the update API does not accept a replacement value.

For Android, configure the installed Android SDK and JDK 21, then run:

```powershell
dotnet build App/App.csproj -f net10.0-android -t:SignAndroidPackage -p:EmbedAssembliesIntoApk=true -p:AndroidSdkDirectory=../../../.tools/android-sdk -p:JavaSdkDirectory=../../../.tools/jdk-21
```

Desktop audio uses LibVLC; Windows native binaries are packaged by the project. Linux and macOS require their platform LibVLC runtime. Android audio uses the platform media player. The Android command above produces a development-signed APK containing the application assemblies in `App/bin/Debug/net10.0-android`; a build does not verify playback, browser authentication, device lifecycle, or release signing on a physical device.
