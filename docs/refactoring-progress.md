# Native Refactoring Progress

This file tracks implementation gates from `../Plan de refactorización de Native.md`.
Only the active phase is changed in each phase commit.

## Phase 0 — Baseline and formatting

Status: complete.

Baseline commit: `8f22f4f` (`Baseline Native before refactor`). The baseline review staged 180 Native files and found no credential patterns, generated build outputs, or binaries among the commit candidates. `musify.settings.json` contains empty endpoint and client settings.

Phase 0 changes:

- Add `.editorconfig` for UTF-8, CRLF C# files, four-space indentation, file-scoped namespace style, and the C# naming rules from `AGENTS.md`. Namespace and naming diagnostics are suggestions so the formatter does not convert or rename existing code ahead of phase 1.
- Explicitly ignore `Tests/**/bin`, `Tests/**/obj`, and `.artifacts/`.
- Apply `dotnet format` to the app and both existing test projects. The format and verification logs are under `.artifacts/refactor/phase-0/`.

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: `dotnet build Native.csproj -f net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 errors. The environment emitted NU1900 because vulnerability metadata was unavailable from nuget.org. |
| Android build | Pass: `dotnet build Native.csproj -f net10.0-android --no-restore -p:UseSharedCompilation=false -p:RuntimeIdentifier=android-arm64 -p:AndroidSdkDirectory=../.tools/android-sdk -p:JavaSdkDirectory=../.tools/jdk-21 -p:NuGetAudit=false`; 0 errors. `RuntimeIdentifier=android-arm64` avoids device/ADB selection; no device or emulator was used. |
| Console checks | Pass: `dotnet run --project Tests/Native.Tests.csproj --no-restore -p:UseSharedCompilation=false`. |
| Visual checks | Pass: built and ran the headless VisualTests at 390, 768, 1025, 1200, and 1360 px. Output: `.artifacts/refactor/phase-0/visual-final/`. |
| Formatter | Pass: `dotnet format --verify-no-changes` on `Native.slnx`, `Tests/Native.Tests.csproj`, and `Tests/Visual/Native.VisualTests.csproj`; all exit codes were 0. The test projects were checked directly because `Native.slnx` contains only the app project. |
| Ignore rules | Pass: `Tests/**/bin`, `Tests/**/obj`, and `.artifacts/` resolve to `.gitignore` rules. |

Environment notes:

- The initial Android build without a pinned runtime identifier queried ADB for the device ABI. The sandbox denied its loopback socket (`SocketException 10013`), so the final check pinned `android-arm64` and built successfully without device access.
- VisualTests project-reference framework discovery fails in this environment unless limited to the desktop target: the SDK resolver reports missing workload locator directories (`MSB4276`). The final VisualTests build and run used `-p:TargetFrameworks=net10.0`.
- Formatter workspace loading completed with exit code 0. The Native solution and VisualTests logs report that Android references did not load in the formatter workspace; the Android build above separately passed.
- NU1900 appears on final builds when package vulnerability metadata cannot be reached at nuget.org. It does not block the desktop or Android build. No project setting disables NuGet audit.

All detailed command output is preserved in `.artifacts/refactor/phase-0/`. No application behavior was changed in this phase.

## Phase 1 — Mechanical standardization

Status: complete; parent review approved.

Phase 1 changes:

- Convert handwritten C# namespaces to file-scoped namespaces matching their directories and raise the namespace-style diagnostic to warning.
- Split command types, session-store types, `MediaPlaybackState`, all playback queue DTOs/enums, and API wire records/source-generation context into type-named files. Preserve the polymorphic and JSON source-generation attributes on their original declarations.
- Merge `Components/` and `Presentation/` into `Shared/Components/` with the `Native.Shared.Components` namespace; update XAML class names, selectors, CLR namespace aliases, and C# references.
- Move desktop startup, VLC playback, and desktop session stores to `Platforms/Desktop/`; move Android activity/application, playback, and Keystore session store to `Platforms/Android/`. Keep the playback and session-store factories in their shared responsibility folders and conditionally compile the platform trees.
- Split top-level test helper types into named files and give test files namespaces matching `Tests/` and `Tests/Visual/`. Normalize click handler names to `OnXClicked`.

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: `dotnet build Native.csproj -f net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 errors. NU1900 persists because package vulnerability metadata is unavailable from nuget.org. |
| Android build | Pass: `dotnet build Native.csproj -f net10.0-android --no-restore -p:UseSharedCompilation=false -p:RuntimeIdentifier=android-arm64 -p:AndroidSdkDirectory=../.tools/android-sdk -p:JavaSdkDirectory=../.tools/jdk-21 -p:NuGetAudit=false`; 0 errors, no device/ADB access. |
| Console checks | Pass: `dotnet run --project Tests/Native.Tests.csproj --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`. |
| Visual checks | Pass: built with `-p:TargetFrameworks=net10.0` and ran headless VisualTests at 390, 768, 1025, 1200, and 1360 px. Output: `.artifacts/refactor/phase-1/visual/`. |
| Formatter | Pass: `dotnet format --verify-no-changes` on `Native.slnx`, `Tests/Native.Tests.csproj`, and `Tests/Visual/Native.VisualTests.csproj`; all exit codes were 0. The solution and VisualTests workspace warn that Android references did not load; the Android target was built separately. |
| Structure | Pass: Roslyn audit covered 181 C# files, found no files with multiple top-level types, and found no namespace/path mismatches. `git diff --check` is clean. |
| Visual parity | Pass: all 95 phase1 PNGs match the 95 phase0 reference PNGs by SHA256. |

Detailed build, test, formatter, and visual comparison output is preserved in `.artifacts/refactor/phase-1/`. No behavior or API wire contracts were changed. Phase 2 remains pending parent review.

## Phase 2 — Core boundary and MVVM toolkit

Status: complete; parent review approved.

Phase 2 changes:

- Add `Native.Core`, a `net10.0` AOT-compatible library with the CommunityToolkit.Mvvm 8.4.2 dependency. Move models, API/auth/session services, non-platform playback code, and ViewModels into path-matched `Native.Core.*` namespaces. Move command helpers to `Native.Core/Mvvm/`.
- Exclude nested Core sources from the app compile globs and reference Core from the app. Keep `PlaybackFactory`, `SecureSessionStoreFactory`, and platform implementations in the app. Add app, Core, console-test, and VisualTests projects to `Native.slnx`.
- Link `musify.settings.json` as an embedded resource in Core and remove the app's duplicate resource. Auth configuration tests verify the embedded fallback and environment-variable precedence.
- Inject `IAuthenticationRedirectFlow` into Core authentication. Keep desktop loopback/browser handling in `Platforms/Desktop/`, Android intent/callback handling and its registered URI validation in `Platforms/Android/`, and create the flow through an app-side factory. Preserve the five-minute timeout, callback redirect/state checks, PKCE S256 exchange, token exchange, and Android `MainActivity` callback dispatch.
- Change the console test harness to reference only Core. Move the Windows DPAPI integration check to VisualTests, which references the app. Its temporary files stay under Native `.artifacts`.
- Use Toolkit `ObservableObject` directly instead of a handwritten observable base. Convert the simple `TrackViewModel` properties and `UploadDraftViewModel.IsExplicit` to generated observable properties. Use Toolkit `RelayCommand` for synchronous commands. Keep the existing async command helpers because their UI `Execute` path enforces `CanExecute` and single-flight execution while `ExecuteAsync` deliberately bypasses those guards.

Validation results:

| Gate | Result |
| --- | --- |
| Core build | Pass: `dotnet build Native.Core/Native.Core.csproj --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 warnings and 0 errors. |
| Desktop build | Pass: `dotnet build Native.csproj -f net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 warnings and 0 errors. |
| Android build | Pass: `dotnet build Native.csproj -f net10.0-android --no-restore -p:UseSharedCompilation=false -p:RuntimeIdentifier=android-arm64 -p:AndroidSdkDirectory=../.tools/android-sdk -p:JavaSdkDirectory=../.tools/jdk-21 -p:NuGetAudit=false`; 0 warnings and 0 errors. No device or emulator was used. |
| Console checks | Pass: `dotnet run --project Tests/Native.Tests.csproj --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`. Includes fake redirect checks for valid PKCE exchange, rejected redirect/state, cancellation, and embedded configuration fallback/precedence. |
| VisualTests build | Pass: `dotnet build Tests/Visual/Native.VisualTests.csproj -f net10.0 -p:TargetFrameworks=net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false -m:1`; 0 warnings and 0 errors. |
| Visual checks | Pass: ran `dotnet Tests/Visual/bin/Debug/net10.0/Native.VisualTests.dll .artifacts/refactor/phase-2/visual`; all headless checks completed at 390, 768, 1025, 1200, and 1360 px. |
| Visual parity | Pass: all 95 phase2 PNGs match the 95 phase1 PNGs by SHA256. |
| Formatter | Pass: `dotnet format Native.slnx --verify-no-changes --no-restore --severity warn`; exit code 0. The workspace reports that Android references did not load; the Android build above passed separately. The solution now includes all four app/Core/test projects. |
| Boundaries | Pass: Core has no Avalonia, Android, LibVLC, or `Native.Platforms` references; `Tests/Native.Tests.csproj` references Core only. DPAPI coverage runs in the app-referencing VisualTests harness. |
| Diff hygiene | Pass: `git diff --check` is clean. |

Detailed build, test, formatter, and visual comparison output is preserved in `.artifacts/refactor/phase-2/`. Environment notes: the sandbox could not reach NuGet for the new package, so `CommunityToolkit.Mvvm` was restored once through the approved project-scoped restore and is now cached. The desktop-only VisualTests project-reference build needs `-m:1` in this environment; its parallel child-worker negotiation exited with no reported errors. Formatting workspace Android-reference warnings remain an environment limitation, covered by the separate passing Android build. No device, emulator, browser, or real service was used.

## Phase 3 — Composition, navigation, and UI services

Status: complete; awaiting parent review.

Phase 3 changes:

- Add the app-side AppComposition root, which creates exactly one shared HttpClient for authentication, API access, and remote playback. It owns the application services and playback resources, keeps anonymous playback available when service configuration is absent or invalid, and cleans up partial construction failures. MainView no longer constructs services. Desktop shutdown keeps its bounded three-second disposal; Android host detachment disposes its attached composition.
- Add Core contracts for typed NativeRoute navigation, asynchronous confirmation, file picking, and UI dispatch. NavigationService owns route history, guards, account intent, transient editor routes, queue return, and repeat-route refresh events. Migrate route sources to enum values and XAML x:Static route tags.
- Move shell views to Shell/ and app startup/composition to App/. Add Avalonia dialog and dispatcher adapters under Shell/Services/. Playlist-delete confirmation is awaitable and resolves false for cancellation, disposal, or an occupied modal. Dialog teardown removes handlers and restores shell blur/input state.
- Move StorageProvider dialogs, filters, image metadata checks, and audio validation into AvaloniaFilePickerService. Async audio enumeration preserves the accepted file prefix if a later selected file is invalid; image purpose retains each editor's caption/error behavior. Per-view cancellation discards selections after detachment.
- Migrate the context-menu confirmation and visual fixture to injected services/composition. Add navigation, dialog/composition cleanup, queue-back, and attached-page regression checks. Preserve the existing rendered route behavior and all 95 baseline visual captures.

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: dotnet build Native.csproj -f net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false; 0 errors. Two AVLN3001 warnings note that MainView and MainWindow have no public parameterless constructor because they require injected composition. The injected startup path passed the headless window mode; no constructor or warning suppression was added. |
| Android build | Pass: dotnet build Native.csproj -f net10.0-android --no-restore -p:UseSharedCompilation=false -p:RuntimeIdentifier=android-arm64 -p:AndroidSdkDirectory=../.tools/android-sdk -p:JavaSdkDirectory=../.tools/jdk-21 -p:NuGetAudit=false; 0 errors, same two AVLN3001 warnings. No device or emulator was used. |
| Console checks | Pass: dotnet run --project Tests/Native.Tests.csproj --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false, including typed navigation checks. |
| VisualTests build | Pass: dotnet build Tests/Visual/Native.VisualTests.csproj -f net10.0 -p:TargetFrameworks=net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false -m:1; 0 warnings and errors. The desktop-only target override and single-node build avoid the environment's workload locator/child-worker failures. |
| Focused visual modes | Pass: window, pages, and interactions modes. These cover injected MainWindow startup/shutdown, typed navigation/editor transitions, and shell interactions. |
| Full visual checks | Pass: ran headless VisualTests at 390, 768, 1025, 1200, and 1360 px, with output under .artifacts/refactor/phase-3/visual/. |
| Visual parity | Pass: 95 phase3 PNGs match the 95 phase2 PNGs by SHA256; 0 changed/missing and 0 extra captures. |
| Formatter | Pass: dotnet format Native.slnx --verify-no-changes --no-restore --severity warn; exit code 0. The formatter workspace warns that Android references did not load. The Android target was built separately. |
| Boundaries | Pass: one app-created HttpClient is passed to authentication, API, and remote playback. MainView receives composition and uses Core service contracts; Core has no Avalonia/platform dependency. |
| Diff hygiene | Pass: git diff --check is clean. |

The full MainView code-behind remains 368 lines as shell route rendering/layout orchestration; phase 5 is responsible for extracting reusable layout/presenter components. It was not split into partial classes to mask its size. Detailed command output is under .artifacts/refactor/phase-3/ (ignored build/verification artifacts). No real service, device, emulator, or browser was used.

## Phase 4.1 — Profile feature extraction

Status: complete; parent review approved.

Changes:

- Extract profile loading, follow/unfollow, request supersession, profile collections, and profile state into `Native.Core/Features/Profile/ProfileViewModel.cs` (`Native.Core.Features.Profile`, 214 lines). The Core feature uses CommunityToolkit async commands and keeps the app's shared error/loading behavior through a narrow callback, plus focused item factories, the current account generation, account ID, and search follow-state callback.
- Move `UserProfilePage` to `Native/Features/Profile/` (`Native.Features.Profile`) and bind its `DataContext` and compiled XAML bindings to `ProfileViewModel`. Preserve the existing layout and code-behind behavior; responsive layout extraction remains phase 5 work.
- Keep `MusifyViewModel` as a feature composition owner with one `Profile` child property. Remove its profile state, properties, and commands. Search user selection and the shell Account intent now call the child; the profile page receives the child directly.
- Preserve the account boundary: `OnCurrentUserChanged` increments the private-data generation and invalidates the profile request synchronously before posting UI work. Remote session reset, private-session clear, and disposal also invalidate pending profile requests. Profile responses commit only for the latest request and unchanged account generation.
- Retain existing global error semantics: a same-account superseded request that fails may still surface its error, while old-account failures remain suppressed by the root generation guard. Console checks separately gate successful stale responses and stale failures for request supersession and account changes before UI dispatch, and verify follow/unfollow count plus `Search.Users` propagation.
- Migrate the visual fixture and profile checks. Preserve the null-parameter disabled state of the user-profile command.

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: `dotnet build Native.csproj -f net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 errors. Two existing AVLN3001 warnings note that the injected `MainView` and `MainWindow` have no public parameterless constructors. |
| Android build | Pass: `dotnet build Native.csproj -f net10.0-android --no-restore -p:UseSharedCompilation=false -p:RuntimeIdentifier=android-arm64 -p:AndroidSdkDirectory=../.tools/android-sdk -p:JavaSdkDirectory=../.tools/jdk-21 -p:NuGetAudit=false`; 0 errors, the same two AVLN3001 warnings. No device or emulator was used. |
| Console checks | Pass: `dotnet run --project Tests/Native.Tests.csproj --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`, including profile request supersession, account-generation invalidation before queued UI dispatch, unchanged stale-error behavior, command parameter validation, and follow/unfollow state propagation. |
| VisualTests build | Pass: `dotnet build Tests/Visual/Native.VisualTests.csproj -f net10.0 -p:TargetFrameworks=net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false -m:1`; 0 warnings and errors. The desktop-only target override and single-node build avoid the environment's workload locator/child-worker failures. |
| Focused visual modes | Pass: `profile`, `library-profile`, `catalog`, and `live`. These cover the moved page at phone/tablet/desktop widths, visitor follow, user-result navigation, and live-payload replay. |
| Full visual checks | Pass: headless captures at 390, 768, 1025, 1200, and 1360 px under `.artifacts/refactor/phase-4.1/visual/`. |
| Visual parity | Pass: all 95 phase4.1 PNGs match phase3 by SHA256; 0 changed, missing, or extra captures. |
| Formatter | Pass: `dotnet format Native.slnx --verify-no-changes --no-restore --severity warn`; exit code 0. The formatter workspace warns that Android references did not load; the Android build above passed separately. Changed C# files also pass the scoped whitespace verification. |
| Diff hygiene | Pass: `git diff --check` is clean. |

No real service or live account was used. The live-page check replays the repository's saved API snapshot; the other feature checks use local fake API responses.

## Phase 4.2 — Home feature extraction

Status: implementation and validation complete; awaiting parent review.

Changes:

- Add `Native.Core/Features/Home/HomeViewModel.cs` (`Native.Core.Features.Home`, 219 lines) and the separate `HomeLoadRequest` contract. Home owns recent listening tracks, mixes, listening stats and their display text, the three-item library playlist projection, and the Listen now selection workflow. The Toolkit async command preserves single-flight UI execution.
- Preserve the existing loading order: load up to six mixes during signed-in initialization before catalog search; load up to ten listening-history tracks and stats after search. Errors remain partial-load errors and are aggregated with the library errors in their previous order.
- Move `HomePage` to `Native/Features/Home/` and bind directly to `HomeViewModel` with matching compiled bindings. The code-behind continues to own width-responsive presentation behavior; moving that view logic remains phase 5 work.
- Compose one `Home` child in `MusifyViewModel` and remove root-owned Home collections, properties, command, and Listen now workflow. The root continues to orchestrate load timing and supplies narrow track/collection and playback callbacks. `SignInCommand` and `ExploreCommand` are passed as temporary navigation/session actions; phase 4.3 SessionState and Shell navigation contracts are the replacement seam.
- Keep stale-response protection inside Home with both request supersession and account-generation checks. `OnCurrentUserChanged` increments the generation and synchronously invalidates Home before UI dispatch. Remote reset, private-session clear, and disposal also invalidate requests.
- Update the Home route, fixture accessors, library projection, and existing track state checks. Console coverage verifies limits, derived stats, playlist cards, account reset, latest successful response, successful stale-response rejection, synchronous invalidation before queued UI handling, and local/remote/mix Listen now choices.

Validation results:

| Gate | Result |
| --- | --- |
| Core build | Pass: `dotnet build Native.Core/Native.Core.csproj --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 warnings and errors. |
| Desktop build | Pass: `dotnet build Native.csproj -f net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 errors, with the two existing AVLN3001 injected-constructor warnings for MainView and MainWindow. |
| Android build | Pass: `dotnet build Native.csproj -f net10.0-android --no-restore -p:UseSharedCompilation=false -p:RuntimeIdentifier=android-arm64 -p:AndroidSdkDirectory=../.tools/android-sdk -p:JavaSdkDirectory=../.tools/jdk-21 -p:NuGetAudit=false`; 0 errors, the same two AVLN3001 warnings. No device or emulator was used. |
| Console checks | Pass: `dotnet run --project Tests/Native.Tests.csproj --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`, including Home loading, stale success, account invalidation, and Listen now choices. |
| VisualTests build | Pass: `dotnet build Tests/Visual/Native.VisualTests.csproj -f net10.0 -p:TargetFrameworks=net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false -m:1`; 0 warnings and errors. |
| Focused visual checks | Pass: `catalog` and `states`. The moved Home route is also exercised by the full capture suite at all five viewport widths. |
| Full visual checks | Pass: headless captures at 390, 768, 1025, 1200, and 1360 px under `.artifacts/refactor/phase-4.2/visual/`. |
| Visual parity | Pass: 95 phase4.2 PNGs match phase4.1 by SHA256; 0 changed, missing, or extra captures. |
| Formatter | Pass: `dotnet format Native.slnx --verify-no-changes --no-restore --severity warn`; exit code 0. The workspace reports that Android references did not load; the separate Android build passed. |
| Diff hygiene | Pass: `git diff --check` is clean. |

Command output and captures are saved under `.artifacts/refactor/phase-4.2/`. No live account, real service, device, or emulator was used. Phase 4.3 remains gated on parent review.

## Phase 4.3 — Session state and library store

Status: implementation and validation complete; awaiting parent review.

Changes:

- Add `Native.Core/State/SessionState.cs`, which owns the current account, the account generation, and cancellation scopes for account-bound work. Leases (`SessionLease`, `SessionChange`) let services and view models reject responses that belong to a previous account or generation. Sign-in, restore, and sign-out run through transition cancellation.
- Add `Native.Core/State/LibraryStore.cs` with immutable `LibrarySnapshot` values, section-level refresh versions, and the per-kind services `TrackLibraryService`, `PlaylistLibraryService`, `AlbumLibraryService`, and `LibraryWriteService`. The store owns tracks, playlists, albums, favorites, likes, and CRUD results, with partial-failure reporting per section.
- Add `Native.Core/Features/Library/` (`LibraryViewModel`, `LibraryEditorViewModel`, `LibraryProjection`) and compose it as the `Library` child of `MusifyViewModel`. Remove the root-owned library collections, likes, and CRUD commands. Private data is cleared through the session, not through individual view models.
- Route account-change invalidation through `SessionState.Changed`. Profile, Home, Search, and Library invalidate their pending requests before UI dispatch, so a delayed response from a previous account cannot repopulate private data.
- Update the console checks: session epochs and leases, library store snapshots and partial failures, like/favorite ordering, cover upload sequencing, and cross-account stale responses. Test helpers share one `MusifyApiClient` per `HttpClient`, because the client sets `BaseAddress` on construction.

File size notes for review: `LibraryStore.cs` is 317 lines and `LibraryViewModel.cs` is 308 lines, both above the 300-line limit. Both hold one cohesive responsibility (snapshot and refresh/write orchestration; collection projection and selection). Splitting them further would only forward calls. `MusifyViewModel.cs` falls from 1,861 to 1,163 lines; the editors (4.4), playback (4.5), and shell (4.7) remain.

Validation results:

| Gate | Result |
| --- | --- |
| Core build | Pass: `dotnet build Native.Core/Native.Core.csproj --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 warnings and errors. |
| Desktop build | Pass: `dotnet build Native.csproj -f net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 errors, 2 existing AVLN3001 warnings. |
| Android build | Pass: `dotnet build Native.csproj -f net10.0-android --no-restore -p:UseSharedCompilation=false -p:RuntimeIdentifier=android-arm64 -p:AndroidSdkDirectory=../.tools/android-sdk -p:JavaSdkDirectory=../.tools/jdk-21 -p:NuGetAudit=false`; 0 errors, same 2 warnings. No device or emulator was used. |
| Console checks | Pass: `dotnet run --project Tests/Native.Tests.csproj --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 150 PASS lines, exit 0. Output: `.artifacts/refactor/phase-4.3/console.txt`. |
| VisualTests build | Not valid at this commit: the VisualTests project did not compile (it still referenced commands moved into `LibraryEditorViewModel`). The captures below were produced by an earlier binary; see the correction. |
| Visual checks | Invalid; superseded by phase 4.4. |
| Visual parity | Invalid; withdrawn. |

Test-only corrections made during this phase: the library write checks reused an already-started `HttpClient`; one expectation assumed one playlist after a refresh that the mock server returns as two; the workflow check that waits for a playlist detail request used `notify: false`, so the session never saw the sign-in and the request was never issued, which caused a hang; and one queue-count assertion was tightened beyond what the test needed. No product behavior was changed to make these pass.

Correction (found during phase 4.4): the phase 4.3 visual gate was not valid. The VisualTests project failed to compile at this commit, so the run that was recorded used a binary from phase 4.2. Phase 4.3 also introduced two regressions that that run could not show: the collection and favorites routes received `LibraryViewModel` as `DataContext`, although their bindings use `MusifyViewModel`. Phase 4.4 restores the correct contexts (see its section).

## Phase 4.4 — Editors

Status: implementation and validation complete; awaiting parent review.

Changes:

- Add `Native.Core/Features/Editors/` with `PlaylistEditorViewModel`, `AlbumEditorViewModel`, `TrackEditorViewModel`, and `UploadViewModel`. Each owns its form state, validation messages, cover asset, saving flag, and save command. Validation strings and the order of checks are unchanged.
- `LibraryEditorViewModel` keeps navigation, return routes and selection, and exposes the three editors as `Playlist`, `Album` and `Track`. `SelectedTrack` now reads `Track.Track`. The dead upload form fields (`UploadTitle`, `UploadTags`, `UploadIsExplicit`) are removed; upload drafts live in `UploadViewModel`, which owns the batch and the account-bound publishing callback.
- Playlist, album, and track pages keep their XAML and compiled bindings, now pointing at the child editors. Their code-behind only forwards cover assets and calls `SaveCommand`.
- Phase 4.3 regression fixed in `Shell/MainView.axaml.cs`: `CollectionDetailPage` and `FavoritesPage` use `MusifyViewModel` again (as in phase 4.2), and `PlaylistEditorPage` and `TrackEditorPage` receive `LibraryViewModel`, which their code expects.
- VisualTests references updated to the moved editor commands (`Library.Editor.*`).

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: `dotnet build Native.csproj -f net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 errors. |
| Android build | Pass: `dotnet build Native.csproj -f net10.0-android --no-restore -p:UseSharedCompilation=false -p:RuntimeIdentifier=android-arm64 -p:AndroidSdkDirectory=../.tools/android-sdk -p:JavaSdkDirectory=../.tools/jdk-21 -p:NuGetAudit=false`; 0 errors. |
| Console checks | Pass: 150 PASS lines, exit 0. Output: `.artifacts/refactor/phase-4.4/console.txt`. |
| VisualTests build | Pass: `dotnet build Tests/Visual/Native.VisualTests.csproj -f net10.0 -p:TargetFrameworks=net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false -m:1`; 0 errors. |
| Visual checks | Pass: full headless run at 390, 768, 1025, 1200, and 1360 px; output under `.artifacts/refactor/phase-4.4/visual-final/`. |
| Visual parity | Pass: all 95 phase 4.4 PNGs match phase 4.2 by SHA256 (checked per file with PIL). |

The 95-capture parity gate is the first valid one since phase 4.2.

## Phase 4.5 — PlaybackCoordinator

Status: implementation and validation complete; awaiting parent review.

Changes:

- Add `Native.Core/PlayBack/PlaybackCoordinator.cs` (local queue, stream loading, play/pause, next/previous, seek, shuffle/repeat, ended handling, listen tracking, identity and private-state reset), `PlaybackCoordinator.Remote.cs` (remote start/take-over/select/remove/move, polling, remote operations), and `PlaybackCoordinator.Snapshot.cs` (snapshot application, checkpoints, remote session reset, queue errors). The split keeps each file below the 300-line limit.
- `MusifyViewModel` creates the coordinator, subscribes to its `CommandsChanged` and forwards its `PropertyChanged`, and exposes the playback state as read-only forwarders. Commands call the coordinator. Pages and bindings are unchanged.
- Add `Native.Core/Mvvm/CollectionOps.cs` for the collection helpers shared by the coordinator and the view model. `RemoveById` keeps the original single-item behavior.
- Event subscriptions for playback and remote queue move into the coordinator; the view model keeps only session, profile, home and search invalidation, passed to it as callbacks.

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: 0 errors. |
| Android build | Pass: 0 errors. |
| Console checks | Pass: 150 PASS lines, exit 0, including the remote playback and queue checks. |
| VisualTests build | Pass: 0 errors. |
| Visual checks | Pass: full headless run; output under `.artifacts/refactor/phase-4.5/visual/`. |
| Visual parity | Pass: all 95 phase 4.5 PNGs match phase 4.2 by SHA256 (checked per file). |

## Phase 4.6 — Player and queue view models

Status: implementation and validation complete; awaiting parent review.

Changes:

- Add `Native.Core/Features/Player/PlayerViewModel.cs`: now-playing state, transport commands (play/pause, previous, next, shuffle, repeat, seek, take over), volume, and account-change notification, all backed by `PlaybackCoordinator`.
- Add `Native.Core/Features/Queue/QueueViewModel.cs`: the queue items, current track, and the remove and move commands.
- `MusifyViewModel` composes `Player` and `Queue`, forwards their property notifications for existing subscribers, and no longer owns playback commands or playback properties.
- Bindings in `PlayerBar`, `NowPlayingPage`, `QueuePanel`, `MainView` and the music context menu now use `Player.` and `Queue.Items` paths. The code-behind uses the same members through the child view models.
- Console and VisualTests references updated to the child view models.

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: 0 errors. |
| Android build | Pass: 0 errors. |
| Console checks | Pass: 150 PASS lines, exit 0. |
| VisualTests build | Pass: 0 errors. |
| Visual checks | Pass: full headless run; output under `.artifacts/refactor/phase-4.6/visual/`. |
| Visual parity | Pass: all 95 phase 4.6 PNGs match phase 4.2 by SHA256 (checked per file). |

## Phase 4.7 — Shell state

Status: implementation and validation complete; awaiting parent review.

Changes:

- Add `Native.Core/Features/Shell/ShellViewModel.cs`, which owns the application-wide busy state and the single error message. `RunAsync` replaces the view model's loading helper with the same single-flight count, account-generation check, and cancellation behavior.
- `MusifyViewModel` composes `Shell` and forwards `ErrorMessage`, `HasError`, `IsLoading` and `IsBusy`. Error and loading notifications still reach the command and child view models through the same callbacks. Playback error messages go through `Shell.SetErrorMessage`.
- `MusifyViewModel` is 459 lines after this phase (1,861 at the start of phase 4). It still owns session orchestration (sign-in, sign-out, account reset, initialization), which the plan's 250-line target would move in a later step.

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: 0 errors. |
| Android build | Pass: 0 errors. |
| Console checks | Pass: 150 PASS lines, exit 0. |
| VisualTests build | Pass: 0 errors. |
| Visual checks | Pass: full headless run; output under `.artifacts/refactor/phase-4.7/visual/`. |
| Visual parity | Pass: all 95 phase 4.7 PNGs match phase 4.2 by SHA256 (checked per file). |

## Phase 5 — Minimal code-behind (in progress)

Status: first slice complete; the rest of the phase is pending.

Changes so far:

- Move the liked-songs filter, the displayed list and the row numbering out of `FavoritesPage` into `Native.Core/Features/Favorites/FavoritesViewModel.cs`. The search boxes bind to `Favorites.SearchText` and the lists to `Favorites.DisplayedTracks`. `FavoritesPage` keeps only the responsive layout.
- The visual test that manipulated the favorites list now uses the view model.

Remaining in phase 5: the other page code-behinds (collection detail, upload, user profile, music, albums, track and album editors, search) and the responsive layouts in `MainView` (381 lines).

Validation results for this slice:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: 0 errors. |
| Android build | Pass: 0 errors. |
| Console checks | Pass: 150 PASS lines, exit 0. |
| VisualTests build and run | Pass. |
| Visual parity | Pass: all 95 captures match phase 4.2 by SHA256 (checked per file). |

## Phase 5 — Search results view model (slice 2)

Status: slice complete; the rest of phase 5 is pending.

- Add `Native.Core/Features/Search/SearchResultsViewModel.cs`, which owns the search category, the lists shown for it, the header, the counts, the section and tab visibility, the top result and the empty-state text. Its `SelectCategory` clears a genre when "All" is chosen, as the page did.
- `SearchPage` binds its header, tabs, sections, lists, counts and empty state to `Results`. Its code-behind keeps the responsive layout, scroll paging and the active-tab classes.

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: 0 errors. |
| Android build | Pass: 0 errors. |
| Console checks | Pass: 150 PASS lines, exit 0. |
| VisualTests build and run | Pass. |
| Visual parity | Pass: all 95 captures match phase 4.2 by SHA256 (checked per file). |

## Phase 5 — Music and albums view models (slice 3)

Status: slice complete; the rest of phase 5 is pending.

- Add `Native.Core/Features/Music/MusicLibraryViewModel.cs` and `MusicStatusFilter.cs`. The view model owns the uploaded songs search text, the genre and status filters, the filtered list, the genre choices, the empty and no-match states, the heading and subtitle, and the pending delete confirmation. It is composed as `MusifyViewModel.Music` and reads the tracks from `LibraryViewModel`.
- Add `Native.Core/Features/Albums/AlbumsViewModel.cs` and `AlbumPlaylistTarget.cs`. It exposes the album cards, the albums empty state, and the playlists an album can be added to. It is composed as `MusifyViewModel.Albums`.
- `TrackViewModel.AddedDateText` takes over the "Added" date formatting that `MusicPage` ran for every row.
- `MusicPage` and `AlbumsPage` use `MusifyViewModel` as their `DataContext`, so `Shell/MainView.axaml.cs` no longer routes them to `Library`. Their bindings use `Music.*`, `Albums.*` and `Library.*` paths. `MusicPage` shows `Music.DisplayedTracks` and `Library.MyTracks` (mobile list) directly.
- `MusicPage` keeps `ComboBoxItem` entries in both filters, because the color checks inspect them. The genre entries are built from `Music.GenreOptions`, and each status entry carries a `MusicStatusFilter` tag. The filters reset when the page opens, which matches the empty filters of the page that was previously created on each navigation.
- Code-behind that remains: view initialization, `UpdateResponsiveLayout`, inline editor mounting, row pointer and key handling, combo box synchronization, and forwarding of the delete confirmation. `AlbumsPage` keeps the album context menu construction and its keyboard handling, which are purely visual.
- `LibraryPage` has no filtering, sorting or form state. Its remaining code is responsive layout, gallery sizing and shortcut routing, so it is unchanged in this slice.
- Behavior difference: a track tag that is literally named "All genres" was treated as "no genre filter" by the old string comparison; it is now filtered like any other genre. No other behavior was changed.
- Files changed in this slice were converted to CRLF to match `.editorconfig`. Git stores them as LF (`core.autocrlf=true`), so `git diff` shows only the real edits.

File size notes: `Pages/MusicPage.axaml.cs` falls from 262 to 226 lines. `Pages/AlbumsPage.axaml.cs` falls from 252 to 251 lines; its remaining size is the context menu construction, which is visual. `Pages/LibraryPage.axaml.cs` stays at 124 lines. `MusicLibraryViewModel.cs` is 129 lines and `AlbumsViewModel.cs` is 27 lines, both below the 250-line limit. `MusifyViewModel.cs` is 477 lines (470 at the start of this slice).

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: `dotnet build Native.csproj -f net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 errors. Warnings: the two existing AVLN3001 injected-constructor warnings and one CS8602 in `LibraryViewModel.cs`, which this slice does not change. |
| Android build | Pass: `dotnet build Native.csproj -f net10.0-android --no-restore -p:UseSharedCompilation=false -p:RuntimeIdentifier=android-arm64 -p:AndroidSdkDirectory=../.tools/android-sdk -p:JavaSdkDirectory=../.tools/jdk-21 -p:NuGetAudit=false`; 0 errors, the same two AVLN3001 warnings. No device or emulator was used. |
| Console checks | Pass: `dotnet run --project Tests/Native.Tests.csproj --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 150 PASS lines, exit 0. Output: `.artifacts/refactor/phase-5c-console.txt`. |
| VisualTests build | Pass: `dotnet build Tests/Visual/Native.VisualTests.csproj -f net10.0 -p:TargetFrameworks=net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false -m:1`; 0 warnings and 0 errors. |
| Visual checks | Pass: full headless run, exit 0, with the existing editor, list, music and album checks. Output under `.artifacts/refactor/phase-5c/visual/`. The VisualTests project was not changed. |
| Visual parity | Pass: all 95 phase 5c PNGs match the phase 4.2 PNGs by SHA256; 0 changed, missing or extra captures. Comparison: `.artifacts/refactor/parity-5c.txt` against `.artifacts/refactor/parity-ref-5c.txt`. |
| Formatter | Not clean repo-wide. Every file changed in this slice passes. The remaining findings predate this slice: files untouched here are LF while `.editorconfig` requires CRLF (for example `Native.Core/Features/Editors/AlbumEditorViewModel.cs`), and `Tests/SessionStateChecks.cs` has three whitespace findings. Output: `.artifacts/refactor/phase-5c-verify.txt`. |

## Phase 5 — Minimal code-behind (slice 4)

Status: slice complete; the rest of phase 5 is pending (the upload and editor pages, and the responsive layouts in `MainView`).

- Add `Native.Core/Features/Collections/CollectionDetailViewModel.cs`, with the enums `CollectionMetadataField` and `MetadataSaveOutcome`. It owns the track search and `DisplayedTracks` (row numbers included), the count and duration text, the description text and its placeholder, inline title and description validation and saving, the metadata edit permission, and the playlist delete confirmation. It follows `LibraryViewModel.SelectedCollection` while active. `MainView` creates one per visit, so the search text and open editors still reset on each navigation.
- Add `Native.Core/Features/Profile/UserProfilePageViewModel.cs`, one per visit, wrapping `ProfileViewModel`. It owns the "all songs" mode, section visibility, the counts, the follow button text and the initials. It refreshes when the profile, the follow state or its collections change, and raises `PresentationChanged` so the page re-runs its layout.
- `HomeViewModel` gains `HasMixes` and the empty-state title, description, action label and action command (sign in or explore). `HomePage` binds them instead of assigning them in layout code.
- `QueueViewModel.IsEmpty` drives the "Your queue is empty" text in `NowPlayingPage`.
- `CollectionDetailPage` now uses `CollectionDetailViewModel` as its data context, and `UserProfilePage` uses `UserProfilePageViewModel`, both with accurate `x:DataType`. `Shell/MainView.axaml.cs` creates them per visit.
- Code-behind that remains: view initialization, `UpdateResponsiveLayout`, the profile card and song sizing, Home hero and shelf layout, inline editor focus and blur suppression, editor visibility toggles, scroll reset, context menus, and the now-playing play/pause icon and shuffle/repeat accent mapping.
- `Tests/Visual/CollectionAuditChecks.cs` reads the displayed tracks from the page's view model, because `DisplayedTracks` moved.

File sizes (`wc -l`): `Pages/CollectionDetailPage.axaml.cs` 336 to 248; `Features/Profile/UserProfilePage.axaml.cs` 275 to 222; `Features/Home/HomePage.axaml.cs` 162 to 136; `Pages/NowPlayingPage.axaml.cs` 133 to 127. New: `CollectionDetailViewModel.cs` 212 lines and `UserProfilePageViewModel.cs` 129. `HomeViewModel.cs` 220 to 235, `QueueViewModel.cs` 36 to 38. `Shell/MainView.axaml.cs` 381 to 384. `MusifyViewModel.cs` is unchanged at 477 lines, and `MainView.axaml.cs` (384) is still above the 300-line limit from earlier slices.

Behavior differences:

- Home empty state: the title, description, action label and action command now follow the sign-in state as soon as it changes. Before, they were refreshed only on the next layout pass. No captured state differs.
- The playlist delete confirmation's open flag is now two-way, so it also updates when the panel closes itself. The panel's visible behavior is unchanged.

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: `dotnet build Native.csproj -f net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 errors. The three warnings predate this slice (two AVLN3001 and one CS8602 in `LibraryViewModel.cs`). |
| Android build | Pass: `dotnet build Native.csproj -f net10.0-android --no-restore -p:UseSharedCompilation=false -p:RuntimeIdentifier=android-arm64 -p:AndroidSdkDirectory=../.tools/android-sdk -p:JavaSdkDirectory=../.tools/jdk-21 -p:NuGetAudit=false`; 0 errors, the same two AVLN3001 warnings. No device or emulator was used. |
| Console checks | Pass: `dotnet run --project Tests/Native.Tests.csproj --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 150 PASS lines, exit 0. Output: `.artifacts/refactor/phase-5d-console.txt`. |
| VisualTests build | Pass: `dotnet build Tests/Visual/Native.VisualTests.csproj -f net10.0 -p:TargetFrameworks=net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false -m:1`; 0 warnings, 0 errors. |
| Visual checks | Pass: full headless run, exit 0. Output: `.artifacts/refactor/phase-5d/visual/`. |
| Visual parity | Pass: all 95 phase 5d PNGs match the phase 4.2 PNGs by SHA256; 0 changed, missing or extra. Comparison: `.artifacts/refactor/parity-5d-final.txt` against the phase 4.2 hashes. |
| Formatter | Pass: `dotnet format whitespace` and `dotnet format style --verify-no-changes` are clean for every file touched in this slice, including `Tests/Visual/CollectionAuditChecks.cs`. |

## Phase 5 — Minimal code-behind (slice 5)

Status: slice complete. The four editor and upload pages keep only view initialization, `UpdateResponsiveLayout`, picker and bitmap plumbing, and focus or keyboard handling. The rest of phase 5 (for example the music and albums pages, and the responsive layouts in `MainView`) is pending.

- `PlaylistEditorViewModel` owns the visibility as the new enum `PlaylistVisibility` (no string literals), the dialog title and save label, the cover state (`ShowExistingCover`, `ShowCoverHint`), and the validation message with its visibility. The save button runs `SaveCommand`.
- `AlbumEditorViewModel` owns the release year text, the song search text (`SongSearchText`, applied to a new `TrackViewModel.IsFilteredOutOfAlbumSearch` flag that the rows bind with `Classes.filtered-out`), the mobile two-step flow (`MobileSubmitCommand`, `MobileBackCommand`, header and submit text), the selected song count text, and the cover hint and validation. `LibraryEditorViewModel.CancelAlbumCommand` clears the song selection before it cancels the editor.
- `TrackEditorViewModel` owns the title and genres (the three layout inputs bind to one title), the save label and `CanSave`, the explicit flag, the song position text, the compact cover placeholder, and the validation message. The view sets `IsInlineLayout` so the inline editor keeps its "Save" label. The genre pickers are imperative controls, so the view mirrors each picker's selection into `Tags`.
- `UploadViewModel` now carries the library reference, the batch, the draft editor, the page error, the removal confirmation and `UploadCommand`. `MainView` creates one per visit, so the upload page's `DataContext` is the upload view model. The new `UploadDraftEditorViewModel` owns the open draft's title, genres, explicit flag, pending cover, file count text and validation. `UploadBatchViewModel` gains `HasDrafts`, `CanAddFiles` and `UploadButtonText`.
- Code-behind that remains: `UpdateResponsiveLayout` and its helpers in each page, the file pickers and cover bitmaps, the per-row picker wiring in `UploadPage`, and the add/remove song click forwarding in `AlbumEditorPage`.

File sizes (`wc -l`, before to after): `Pages/UploadPage.axaml.cs` 280 to 275; `Pages/TrackEditorPage.axaml.cs` 255 to 175; `Pages/AlbumEditorPage.axaml.cs` 171 to 103; `Pages/PlaylistEditorPage.axaml.cs` 121 to 91. View models: `AlbumEditorViewModel.cs` 113 to 209; `TrackEditorViewModel.cs` 143 to 190; `PlaylistEditorViewModel.cs` 139 to 170; `UploadViewModel.cs` 24 to 96; `UploadBatchViewModel.cs` 57 to 68. New: `UploadDraftEditorViewModel.cs` 97 and `PlaylistVisibility.cs` 7. Every file stays within the limits (250 for view models, 300 for other files).

Behavior differences:

- Playlist visibility: a server value other than `Public` now loads as `Private`, and a save sends `Private` back. Before, the raw string was sent back unchanged. Only values other than `Public` and `Private` are affected.
- Save, create and upload buttons now go through commands whose `CanExecute` checks the saving and loading state. A second click during a save is ignored, where the old click handler ran the save again. The headless captures do not cover that state.
- The album search box (desktop and mobile) now shares one query. Before, each box held its own text. Changing the width between the two layouts now shows the same query in the box that was hidden.
- The album song filter is stored on the shared track rows and cleared when the album editor resets. Rows that appear later (for example after a library refresh during a search) now follow the current query.
- The track editor's save label and enabled state now follow the view model on every change, including after a failed save. Before, they refreshed only on certain events, so a failed save could leave the label stale until the next edit.

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: `dotnet build Native.csproj -f net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 errors. The three warnings predate this slice (CS8602 in `LibraryViewModel.cs`, two AVLN3001). Output: `.artifacts/refactor/phase-5e-build-desktop.txt`. |
| Android build | Pass: `dotnet build Native.csproj -f net10.0-android --no-restore -p:UseSharedCompilation=false -p:RuntimeIdentifier=android-arm64 -p:AndroidSdkDirectory=../.tools/android-sdk -p:JavaSdkDirectory=../.tools/jdk-21 -p:NuGetAudit=false`; 0 errors, the two AVLN3001 warnings. Output: `.artifacts/refactor/phase-5e-build-android.txt`. |
| Console checks | Pass: `dotnet run --project Tests/Native.Tests.csproj --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 150 PASS lines, 0 FAIL, exit 0. Output: `.artifacts/refactor/phase-5e-console.txt`. |
| VisualTests build | Pass: `dotnet build Tests/Visual/Native.VisualTests.csproj -f net10.0 -p:TargetFrameworks=net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false -m:1`; 0 warnings, 0 errors. |
| Visual checks | Pass: `dotnet Tests/Visual/bin/Debug/net10.0/Native.VisualTests.dll .artifacts/refactor/phase-5e/visual`, exit 0, no failures. Output: `.artifacts/refactor/phase-5e-visual.txt`. |
| Visual parity | Pass: all 95 phase 5e PNGs match the phase 4.2 PNGs by SHA256; 0 changed, missing or extra. Comparison: `.artifacts/refactor/parity-5e.txt` against `.artifacts/refactor/parity-ref-5e.txt`. |
| Formatter | Pass: `dotnet format whitespace` and `dotnet format style --verify-no-changes` exit 0 for every `.cs` file touched in this slice (list in `.artifacts/refactor/phase-5e-files.txt`). The XAML files are not checked by `dotnet format`. |

## Phase 5 — Responsive layout (slice 6)

Status: partial. The viewport class mechanism is in place and three `UpdateResponsiveLayout` methods are removed. The other responsive methods remain for the reasons below, so phase 5 stays open.

Changes:

- Add `Shared/Behaviors/ViewportClasses.cs`. The attached property `IsSource` marks the shell root (`Shell/MainView.axaml`). The attached property `IsTracked` on any control keeps the classes `viewport-compact` (application width <= 1024), `viewport-phone` (<= 767) and `viewport-narrow` (<= 600) in sync with the nearest source's bounds, or with the control's own bounds when no source exists. Pages then select on these classes in their `Styles`, so the width values live in XAML.
- `FavoritesPage`: the desktop and mobile layouts switch by class. `UpdateResponsiveLayout` is removed.
- `ExplorePage`: the page margin and the genre pill minimum width switch by class. `UpdateResponsiveLayout` is removed, together with its `LayoutUpdated` hook.
- `AlbumEditorPage`: the desktop and mobile editors switch by class. `UpdateResponsiveLayout` is removed.

Kept, with reasons:

- `AlbumsPage`: the empty state, create button and album scroller depend on whether albums exist. `AlbumsViewModel.HasAlbums` is a plain getter with no change notification, so a binding would not refresh. The subtitle also changes by breakpoint. Migrating needs a notification from the view model first.
- `LibraryPage`: the gallery card width, column count and card layout come from the measured content width (genuinely visual). The mobile create button combines the breakpoint with `HasPlaylists`.
- `SearchPage`: result wrap widths, item heights and column counts are computed from the page's own available width.
- `MusicPage`: the wide-table decision uses the measured width of the desktop track library.
- `PlaylistEditorPage`: the dialog size uses the page's own width and height, and the height rule (`Bounds.Height <= 568`) is not a width breakpoint.
- `NowPlayingPage`: the artwork size and title max width are computed from the page size.
- `UploadPage`: the layout combines the breakpoint with the draft state and sets row heights and editor sizes in code.
- `CollectionDetailPage`, `UserProfilePage`, `HomePage`, `PlayerBar`, `QueuePanel`, `TopBar` and `Shell/MainView.axaml.cs`: not migrated in this slice. Their methods are unchanged, and they still need a review against the viewport classes. Some compute sizes from measured bounds, as above.

Line counts (`wc -l`, before to after): `Pages/FavoritesPage.axaml.cs` 23 to 11; `Pages/ExplorePage.axaml.cs` 31 to 20; `Pages/AlbumEditorPage.axaml.cs` 103 to 93. `Shell/MainView.axaml.cs` is unchanged at 386, above the 300-line limit from earlier slices.

Behavior differences: none in the captures. The three migrated pages now react to the shell width through the class binding, not to their own `SizeChanged`. The genre pills keep their minimum width when the layout changes, without a `LayoutUpdated` hook.

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: `dotnet build Native.csproj -f net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 errors. The warnings are the pre-existing CS8602 in `LibraryViewModel.cs` and the two AVLN3001 for `MainView.axaml` and `MainWindow.axaml`. |
| Android build | Pass: `dotnet build Native.csproj -f net10.0-android --no-restore -p:UseSharedCompilation=false -p:RuntimeIdentifier=android-arm64 -p:AndroidSdkDirectory=../.tools/android-sdk -p:JavaSdkDirectory=../.tools/jdk-21 -p:NuGetAudit=false --no-incremental`; 0 errors, the same three warnings. No device or emulator was used. |
| Console checks | Pass: `dotnet run --project Tests/Native.Tests.csproj --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 150 PASS, 0 FAIL, exit 0. Output: `.artifacts/refactor/phase-5f-console.txt`. |
| VisualTests build | Pass: `dotnet build Tests/Visual/Native.VisualTests.csproj -f net10.0 -p:TargetFrameworks=net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false -m:1`; 0 errors. |
| Visual checks | Pass: `dotnet Tests/Visual/bin/Debug/net10.0/Native.VisualTests.dll .artifacts/refactor/phase-5f/visual`, exit 0, 95 captures rendered. Output: `.artifacts/refactor/phase-5f-visual.txt`. |
| Visual parity | Pass: all 95 phase 5f PNGs match the phase 4.2 PNGs by SHA256; 0 changed, missing or extra. Comparison: `.artifacts/refactor/parity-5f.txt`. |
| Formatter | Pass: `dotnet format whitespace` and `dotnet format style --verify-no-changes` exit 0 for the `.cs` files touched in this slice. |

## Phase 5 — Responsive layout (slice 7)

Status: partial. Phase 5 stays in progress. `AlbumsPage` and `LibraryPage` now select their breakpoint and draft-state rules in XAML. The remaining pages listed below are not migrated in this slice.

Changes:

- `AlbumsViewModel` derives from `ObservableObject` and re-raises `HasAlbums` when `LibraryViewModel` raises it. `LibraryViewModel` already raises `HasPlaylists` and `HasAlbums` when a snapshot changes them, so no change was needed there.
- `AlbumsPage` loses `UpdateResponsiveLayout`, its `SizeChanged` and attach hooks, and its `CollectionChanged` subscription. The page margin, subtitle, album scroller, empty state, mobile gallery and mobile create button are styled by `viewport-compact`, plus the bound classes `has-albums` and `no-albums` (`Classes.has-albums="{Binding Albums.HasAlbums}"`). The code-behind keeps the context menus.
- `LibraryPage` loses `UpdateResponsiveLayout`, the `HasPlaylists` property hook and the page-level `compact` class (no style used it). The page margin and spacing, the mobile create margin, the shortcut grid visibility, the create and mobile create buttons (`has-playlists` with `viewport-wide` or `viewport-compact`), the gallery scroll policy and the phone or desktop items panel are now XAML styles. The `ItemsPanel` switch moved from code to a `ItemsControl.library-playlists` style.
- `ViewportClasses` gains `viewport-wide` (application width above 1024), so desktop-only rules select positively and no `:not()` selector is needed.

Kept in code, with reasons (sizes computed from measured content width):

- `LibraryPage.ApplyGallerySizing`: card width, the column margin rule, card height and cover size. They depend on the content width and the column count it implies, so they cannot be expressed as width breakpoints.
- `LibraryPage.UpdateMeasuredLayout`: the shortcut grid column and row count, from the content width.

Not migrated in this slice (still pending, phase 5 stays open):

- `CollectionDetailPage`, `UserProfilePage`, `HomePage`, `UploadPage`: the `UpdateResponsiveLayout` methods set column and row definitions, spacing and sizes per breakpoint. Migrating them needs the layout restructured so that the rules can be styles. Not done here to keep parity.
- `PlayerBar`, `QueuePanel`, `TopBar`: they receive their mode from `MainView` (`SetResponsiveMode`, `SetApplicationWidth`), and some modes are forced (the desktop queue is always desktop). They need a decision about a shared "mode" class before migrating.
- `Shell/MainView.axaml.cs` (386 lines) keeps `UpdateLayoutMode`, which sets grid rows, the track editor host and the queue state from the width. It stays above the 300-line limit.
- Unchanged from slice 6: `MusicPage` (wide-table decision), `SearchPage` (wrap widths and item heights), `PlaylistEditorPage` (dialog size), `NowPlayingPage` (artwork and title width).

File sizes (`wc -l`, before to after): `Pages/AlbumsPage.axaml.cs` 251 to 202; `Pages/AlbumsPage.axaml` 111 to 134; `Pages/LibraryPage.axaml.cs` 124 to 87; `Pages/LibraryPage.axaml` 89 to 119 (the style block moved into the file); `Native.Core/Features/Albums/AlbumsViewModel.cs` 17 to 39; `Shared/Behaviors/ViewportClasses.cs` 91 to 93. `Shell/MainView.axaml.cs` is unchanged at 386.

Behavior differences: none in the captures. The library stack spacing is 16 from the first layout (before, it was 24 until the first layout pass). `AlbumsPage` no longer re-runs layout on each album collection change, only when `HasAlbums` changes, because visibility is the only thing that depended on it.

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: `dotnet build Native.csproj -f net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 errors. The warnings are the pre-existing CS8602 in `LibraryViewModel.cs` and two AVLN3001. |
| Android build | Pass: `dotnet build Native.csproj -f net10.0-android --no-restore ... --no-incremental` (same arguments as slice 6); 0 errors, the same three warnings. No device or emulator was used. |
| Console checks | Pass: 150 PASS, 0 FAIL, exit 0. Output: `.artifacts/refactor/phase-5g-console.txt`. |
| VisualTests build | Pass: 0 errors. Two AVLN3001 warnings for `MainView.axaml` and `MainWindow.axaml`, the same as the desktop build. Output: `.artifacts/refactor/phase-5g-visual-build.txt`. |
| Visual checks | Pass: exit 0, no FAIL lines, 95 captures. Output: `.artifacts/refactor/phase-5g-visual.txt`. |
| Visual parity | Pass: all 95 phase 5g PNGs match the phase 4.2 PNGs by SHA256; 0 changed, missing or extra. Hashes: `.artifacts/refactor/ref-4.2.txt` and `.artifacts/refactor/cur-5g.txt`. |
| Formatter | Pass: `dotnet format whitespace` and `dotnet format style --verify-no-changes` exit 0 for the touched `.cs` files. |

## Phase 5 — Responsive layout (slice 8, closing attempt)

Status: partial. Phase 5 stays open. The shell and the shared components are migrated; the four page layouts (`CollectionDetailPage`, `UserProfilePage`, `HomePage`, `UploadPage`) and the measured-size code listed below remain.

Changes:

- `Shared/Behaviors/ViewportClasses.cs` gains `ForceWide` (attached bool). A control with it, or any descendant of one, always gets `viewport-wide`, whatever the shell width. `DesktopQueue` uses it, so the desktop queue never takes the compact queue rules.
- `QueuePanel`: the `mobile` class, `SetResponsiveMode`, `SizeChanged` and the code that set padding, visibility and the header margin are removed. The shell's `viewport-compact` class drives the mobile layout (padding, background, radius, header and track visibility, up-next label, up-next margin). The up-next text is two labels (`UP NEXT` and `Up next`) shown by class, so no text is swapped in code. Code-behind is 16 lines.
- `TopBar`: `SetResponsiveMode` is removed. The bar tracks its own `viewport-compact` class. Brand, greeting and actions panels hide by style. The guest button uses `IsVisible="{Binding !IsSignedIn}"`, so its visibility no longer needs code. Height, column spacing and the brand margin are styles. Column widths, the window-caption right margin, the window decoration roles and the measured search width (`FitDesktopSearch`) stay in code.
- `PlayerBar` (finished from the uncommitted edits, verified by the gates): breakpoint sizes, spacing, margins and visibility are styles keyed on `viewport-compact` and `viewport-narrow`. `SetApplicationWidth` is removed. The icon state now updates only from view-model property changes, which already covered it.
- `Shell/MainView.axaml.cs`: the mobile and desktop layout moves to styles. Workspace margin and row, the player row and margin, and the track editor host row, column, margin and alignment are style setters keyed on the `mobile`, `queue-open` and `fullscreen-editor` classes. The code keeps the row heights of the root grid, the visibility of each shell region, the queue state and the track-editor width.
- Route rendering moved to `Shell/MainView.Navigation.cs` (navigation guard, navigation requests, `RenderRoute`, dialog background). The track-editor placement moved to `Shell/MainView.TrackEditor.cs`. Both are partial-class files for `MainView`, split by responsibility.

Kept in code, with reasons (grid definitions or measured content):

| File | Method or handler | Why it stays in code |
| --- | --- | --- |
| `Shell/MainView.axaml.cs` | `UpdateLayoutMode`, root row heights | `RowDefinitions` and `ColumnDefinitions` cannot be set by styles. The heights depend on the shell width and the player state. |
| `Shell/MainView.TrackEditor.cs` | `ApplyTrackEditorLayout`, `TrackEditorHost.Width` | The desktop width is `Math.Min(500, Workspace.Bounds.Width)`, a measured value that tracks the open queue. |
| `Shared/Components/TopBar.axaml.cs` | `ApplyLayout` (column widths, caption margin, window roles) | Column definitions cannot be styled. The right margin adds a runtime caption inset. |
| `Shared/Components/TopBar.axaml.cs` | `FitDesktopSearch` | Sizes the search field from the measured greeting and actions width. |
| `Shared/Components/PlayerBar.axaml.cs` | `ApplyGridDefinitions` | Column and row definitions cannot be styled. The breakpoint is read from `viewport-narrow`. |
| `Pages/CollectionDetailPage.axaml.cs` | `UpdateResponsiveLayout` | Not migrated in this slice. The breakpoint sizes can become styles, but the column and row definitions and `MinHeight` from `Bounds.Height` need the restructuring the phase plan describes. Time-boxed. |
| `Features/Profile/UserProfilePage.axaml.cs` | `UpdateResponsiveLayout` | Not migrated in this slice. The avatar, spacing and margin rules can become styles. The identity grid definitions and the follow button row and column stay in code unless the grid is restructured. |
| `Features/Profile/UserProfilePage.axaml.cs` | `ApplyGallerySizing`, `ApplyCreatedSongSizing` | Card width, column count and song grid margin come from the measured width. |
| `Features/Home/HomePage.axaml.cs` | `UpdateLayoutForWidth` | Not migrated. The page spacing, margins and hero height can become styles. The hero offset from `LayoutUpdated` depends on measured content. |
| `Pages/UploadPage.axaml.cs` | `UpdateResponsiveLayout`, `PrepareRows` | Combines the breakpoint with the draft state and sets row heights and editor sizes in code. Not migrated. |
| `Pages/MusicPage.axaml.cs` | `UpdateResponsiveLayout` | Wide-table decision uses the measured width of the desktop track list. |
| `Pages/SearchPage.axaml.cs` | `UpdateLayoutForWidth` | Result wrap widths, item heights and column counts come from the page's own width. |
| `Pages/LibraryPage.axaml.cs` | `ApplyGallerySizing`, `UpdateMeasuredLayout` | Card width, column count and the shortcut grid come from the measured content width. |
| `Pages/PlaylistEditorPage.axaml.cs` | `UpdateResponsiveLayout` | Dialog size comes from the page's own width and height. |
| `Pages/NowPlayingPage.axaml.cs` | `ApplyResponsiveLayout` | Artwork size and title width come from the page size. |
| `Pages/TrackEditorPage.axaml.cs` | `SetResponsiveMode`, `ApplyInlineGridLayout`, `UpdateCoverSize` | Inline grid and cover size are measured. Not audited further in this slice. |
| `Pages/AlbumEditorPage.axaml.cs` | `UpdateSongHeading` (on `SongHeading.SizeChanged`) | Heading sizing depends on the measured header. |
| `Shared/Components/BottomNavigation.axaml.cs` | `OnSizeChanged` | Not audited in this slice. |

Line counts (`wc -l`, HEAD to now): `Shell/MainView.axaml.cs` 386 to 209 (plus `Shell/MainView.Navigation.cs` 166 and `Shell/MainView.TrackEditor.cs` 38, both new); `Shared/Components/TopBar.axaml.cs` 188 to 168; `Shared/Components/QueuePanel.axaml.cs` 45 to 16; `Shared/Components/PlayerBar.axaml.cs` 153 to 112; `Shared/Behaviors/ViewportClasses.cs` 93 to 106.

Behavior differences: none in the captures. Two notes on timing: `TopBar` and `QueuePanel` now react to the shell width through the class binding (after attach), not through a shell call. The player row and margin follow `HasCurrentTrack` through the view-model property change, the same trigger as before.

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: `dotnet build Native.csproj -f net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 errors, 2 warnings (AVLN3001 for `MainView.axaml` and `MainWindow.axaml`). |
| Android build | Pass: `dotnet build Native.csproj -f net10.0-android --no-restore -p:UseSharedCompilation=false -p:RuntimeIdentifier=android-arm64 -p:AndroidSdkDirectory=../.tools/android-sdk -p:JavaSdkDirectory=../.tools/jdk-21 -p:NuGetAudit=false --no-incremental`; 0 errors, 3 warnings. No device or emulator was used. |
| Console checks | Pass: 150 PASS, 0 FAIL, exit 0. Output: `.artifacts/refactor/phase-5h-console.txt`. |
| VisualTests build | Pass: `dotnet build Tests/Visual/Native.VisualTests.csproj -f net10.0 -p:TargetFrameworks=net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false -m:1`; 0 errors. |
| Visual checks | Pass: exit 0, no FAIL lines, 95 captures. Output: `.artifacts/refactor/phase-5h-visual.txt`. |
| Visual parity | Pass: all 95 phase 5h PNGs match the phase 4.2 PNGs by SHA256; 0 differences. Captures: `.artifacts/refactor/phase-5h/visual`. |
| Formatter | Pass: `dotnet format whitespace --verify-no-changes` and `dotnet format style --verify-no-changes` exit 0 for the touched `.cs` files. Touched files use CRLF. |

Phase 5 is not closed. Remaining: the four page layouts in the table above (`CollectionDetailPage`, `UserProfilePage`, `HomePage`, `UploadPage`), and the audit of `BottomNavigation` and the measured editor handlers.

## Phase 6 — Split the services

Status: complete. `Native.Core/Services/AuthenticationService.cs` and `Native.Core/Services/MusifyApiClient.cs` are split into focused types. No behavior change is intended, and the gates below confirm it.

Changes:

- `Native.Core/Auth/` (namespace `Native.Core.Auth`):
  - `AuthenticationService` is the orchestrator. It keeps the session state, the token lock, and the order of the sign-in, refresh, and restore steps.
  - `OidcDiscovery` loads the discovery document and validates endpoints (`ReadEndpoint` moved here; the test reference changed).
  - `PkceRequest` creates the state, verifier, and S256 challenge, and builds the authorization URI with the same query order.
  - `AuthorizationCallback` checks the redirect URI, the state (fixed-time compare), the provider error, and the code.
  - `TokenEndpointClient` posts the authorization-code and refresh grants. `UserInfoClient` reads the subject and name.
  - `RefreshTokenStore` persists the refresh token with the issuer and client ID, and logs persistence failures as before.
  - Small types: `OidcMetadata`, `TokenResponse`, `OidcTokenEndpointException`, `OidcErrorCodes` (error code constants), `OidcJson`.
  - The loopback listener is not in Core. It is the platform redirect flow (`Platforms/Desktop`, `Platforms/Android`), and it stays there because it depends on platform APIs.
- `Native.Core/Api/` (namespace `Native.Core.Api`):
  - `MusifyApiHttp` (internal) is the shared core: base address, bearer header, JSON source-generated contracts, status-code errors, query building, cover URIs, and storage upload.
  - Resource clients: `TracksApi`, `PlaylistsApi`, `AlbumsApi`, `UsersApi`, `ListeningApi` (listening, likes, mixes), `UploadsApi`. Each method keeps its name, route, auth flag, and return type.
  - `MusifyApiClient` remains as the aggregate. It takes the same constructor and exposes `Tracks`, `Playlists`, `Albums`, `Users`, `Listening`, and `Uploads`. Callers in Core, the app, and the tests now call `api.Tracks.SearchTracksAsync(...)` and similar. The constructor sites are unchanged, which keeps the churn small.
  - `CoverSize` (enum: `Small`, `Medium`, `Large`) replaces the cover size string. The default is `Medium`, which maps to `"medium"` as before. Wire values stay the same.
  - `Native.Core/Api/Contracts/` (namespace `Native.Core.Api.Contracts`): the request and response records (`TrackSearchPage`, `TrackSearchItem`, `AlbumSearchPage`, `AlbumSearchItem`, `AlbumPlaylistAddResult`, `AddPlaylistTrackRequest`, `CreateTrackRequest`, `ListeningProgressRequest`, `ToggleLikeRequest`, `TrackUploadUrls`, `TrackUploadUrlsRequest`) and `MusifyJsonContext`. The JSON context is unchanged apart from its namespace.
  - `MusifyApiOptions` and `MusifyApiException` moved to `Native.Core.Api`.
- Auth interfaces and option types stay in `Native.Core.Services` (`IAuthenticationSession`, `IAuthenticationRedirectFlow`, `ISecureSessionStore`, `NativeAuthOptions`, the session stores, `IAccessTokenProvider`). They are shared with the platform code and the tests, so moving them would add churn without a boundary gain. They are candidates for a later pass.
- Namespace updates: `App/AppComposition.cs`, `Native.Core` consumers (features, playback, state, view models), `Tests/*`, and `Tests/Visual/*`. Test references to `AuthenticationService.ReadEndpoint` now use `OidcDiscovery.ReadEndpoint`.
- No console check was added. The existing redirect, session-store, auth-config, and remote-playback checks exercise the split paths, and the console count stays at 150 so the gate is unchanged.

Line counts (`wc -l`, HEAD to now):

| Old type | Lines before | New types (lines after) |
| --- | --- | --- |
| `Services/AuthenticationService.cs` | 491 | `Auth/AuthenticationService.cs` 298, `Auth/RefreshTokenStore.cs` 54, `Auth/TokenEndpointClient.cs` 44, `Auth/OidcDiscovery.cs` 45, `Auth/AuthorizationCallback.cs` 42, `Auth/PkceRequest.cs` 38, `Auth/UserInfoClient.cs` 33, `Auth/OidcTokenEndpointException.cs` 8, `Auth/OidcErrorCodes.cs` 8, `Auth/OidcJson.cs` 9, `Auth/OidcMetadata.cs` 3, `Auth/TokenResponse.cs` 3 |
| `Services/MusifyApiClient.cs` | 332 | `Api/MusifyApiHttp.cs` 155, `Api/TracksApi.cs` 56, `Api/PlaylistsApi.cs` 47, `Api/AlbumsApi.cs` 44, `Api/ListeningApi.cs` 36, `Api/UsersApi.cs` 35, `Api/UploadsApi.cs` 37, `Api/MusifyApiClient.cs` 37, `Api/CoverSize.cs` 9 |

The task brief gave 437 and 260 lines for these files. The actual HEAD sizes are 491 and 332, and the table uses the measured values. Every new file is at or below 300 lines.

Behavior differences: none intended. The known API difference is the type of the cover size argument (enum instead of string). Its only caller uses the default value.

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: `dotnet build Native.csproj -f net10.0 -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 errors, 3 warnings (CS8602 in `LibraryViewModel.cs` and two AVLN3001, all pre-existing). Output: `.artifacts/refactor/phase-6/desktop-build.txt`. |
| Android build | Pass: `dotnet build Native.csproj -f net10.0-android -p:UseSharedCompilation=false -p:RuntimeIdentifier=android-arm64 -p:AndroidSdkDirectory=../.tools/android-sdk -p:JavaSdkDirectory=../.tools/jdk-21 -p:NuGetAudit=false --no-incremental`; 0 errors, the same three warnings. No device or emulator was used. Output: `.artifacts/refactor/phase-6/android-build.txt`. |
| Console checks | Pass: 150 PASS, 0 FAIL, exit 0. Output: `.artifacts/refactor/phase-6/console.txt`. |
| VisualTests build | Pass: `dotnet build Tests/Visual/Native.VisualTests.csproj -f net10.0 -p:TargetFrameworks=net10.0 ...`; 0 errors. |
| Visual checks | Pass: exit 0, no FAIL lines, 95 captures. Output: `.artifacts/refactor/phase-6/visual.txt`. |
| Visual parity | Pass: all 95 phase 6 PNGs match the phase 4.2 PNGs by SHA256; 0 changed, missing, or extra. Comparison: `.artifacts/refactor/phase-6/parity.txt` (empty diff). |
| Formatter | Pass: `dotnet format whitespace` and `dotnet format style --verify-no-changes` exit 0 for every touched `.cs` file in `Native.Core`, `Tests`, and `App`. All touched files use CRLF. |

## Phase 7 — XAML and styles

Status: partial; awaiting parent review. The style split, the color literals and the XAML text centralization are done. The dimension literals in views and the C# user-visible strings are not, and are listed below.

Changes:

- `Styles/ControlStyles.axaml` (448 lines) is split into six files, in the original order, and `App/App.axaml` includes them where it included the old file. The bodies were verified to match the HEAD file line for line.
  - `Styles/TextStyles.axaml` (84): musify switch, text roles, icon and artwork defaults.
  - `Styles/ActionButtonStyles.axaml` (96): sidebar item, collection card text and cover, primary, secondary and icon buttons.
  - `Styles/InputStyles.axaml` (55): TextBox, search field, ComboBox.
  - `Styles/ScrollAndMenuStyles.axaml` (54): scrollbars, profile menu, pointer cursor.
  - `Styles/NavigationAndTrackStyles.axaml` (100): navigation items, recent tracks, shelf cards, text actions, track table rows.
  - `Styles/EmptyStateAndLibraryStyles.axaml` (79): empty states, library gallery and shortcuts.
- Hex colors: the three hex literals outside `Resources/` are tokens. `Musify.Brush.Modal.Scrim` (`PrimitiveColors.axaml`) replaces the confirmation scrim, and `Musify.Elevation.Drawer` (`Brushes.axaml`) replaces the drawer shadow in `TrackEditorPage` and `UploadPage`. Both are theme-independent, so they use `StaticResource`.
- Dimension tokens added: `Musify.Size.IconButton.Minimum`, `Musify.Size.ScrollBar.Thickness`, `Musify.Size.ProfileMenu.Width`, `Musify.Thickness.InlineHorizontal`, `Musify.Thickness.FlyoutPadding`, `Musify.Typography.LineHeight.Size24`. Literals in the styles that already matched a token now use it (`NavigationItemPadding`, `FontSize.Medium`, `LineHeight.Large`).
- Text: `Native.Core/Localization/UiText.cs` (`Native.Core.Localization.UiText`, 203 lines) holds one `const string` per distinct user-visible value. The XAML of `Pages/`, `Features/`, `Shared/Components/` and `Shell/` references them with `{x:Static uitext:UiText.Name}`. Constants are compile-time values, so they work with compiled bindings and AOT. The 299 literal `Text`, `Content`, `Header`, `Watermark`, `Title`, `PlaceholderText`, `Description`, `Message`, `ToolTip.Tip` and `AutomationProperties.Name` attributes map to 194 constants. Values keep their characters exactly, including the trailing space in `"Hello, "`, the curly apostrophes and the `&#10;` line break, which is `\n` in the constant.

Literal counts (`grep`/script over `*.axaml`, excluding `Resources/`, `Tests/`, `bin/`, `obj/`; HEAD `git archive` versus working tree):

| Measure | HEAD | Phase 7 |
| --- | --- | --- |
| Hex color literals in XAML views and styles | 3 | 0 |
| Literal text attributes in XAML views | 299 | 0 (all `x:Static`) |
| Numeric attribute lines in `Styles/` | 77 | 61 |
| Numeric attribute lines in `Pages/`, `Shared/`, `Features/`, `Shell/` | 895 | 895 (unchanged) |
| C# string literals that look like copy (spaces, rough scan) | about 313 lines in `Pages`, `Shell`, `Shared`, `Features`, `Native.Core` | unchanged |

Left as literals, with reasons:

- `Styles/TextStyles.axaml`: switch geometry (52 x 28, thumb 22, radius 14, padding 3), the page-title optical offsets (`RenderTransform`, negative bottom margin) and the `Padding="0,0,0,8"` clip allowance. These are one-off geometry tied to a single control, and naming each one would hide the reason for it.
- `Styles/ScrollAndMenuStyles.axaml`, `Styles/PlaybackRangeStyles.axaml`: the `Opacity` values and the playback range thumb height (14 and 4 px). The range height matches no existing token and has no other user.
- Page, shared component and feature XAML (about 900 numeric attribute lines): grid indexes (`Grid.Row`, `Grid.Column`), `Value` and `Opacity` are not design values and are excluded. The rest is layout geometry, and most of it repeats common values (8, 12, 16, 24 spacing; 13, 14, 16 font sizes; 16 and 8 radii). It was not tokenized in this phase. The next pass should map the spacing and radius values to `Musify.Spacing.*` and `Musify.Radius.*` by property, and the font sizes to `Musify.Typography.FontSize.*`.
- C# copy in code-behind and view models (validation messages, status text, placeholders, accessible names set in code): not moved. Native.Core view models keep their literals. Moving them is the second half of this phase and needs the same `UiText` constants.
- `Pages/AlbumEditorPage.axaml` is 340 lines (339 at HEAD). It is above the 300-line limit before and after this phase. Splitting a XAML view needs a template or a child control, which changes the visual tree, so it is left for a separate change.

Behavior differences: none in the captures. Text, colors and dimensions resolve to the same values as before.

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: `dotnet build Native.csproj -f net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 errors. Warnings are the pre-existing CS8602 in `LibraryViewModel.cs` and two AVLN3001. |
| Android build | Pass: `dotnet build Native.csproj -f net10.0-android --no-restore -p:UseSharedCompilation=false -p:RuntimeIdentifier=android-arm64 -p:AndroidSdkDirectory=../.tools/android-sdk -p:JavaSdkDirectory=../.tools/jdk-21 -p:NuGetAudit=false --no-incremental`; 0 errors, the same three warnings. No device or emulator was used. Output: `.artifacts/refactor/phase-7/android-build.txt`. |
| Console checks | Pass: `dotnet run --project Tests/Native.Tests.csproj --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false`; 150 PASS, 0 FAIL, exit 0. Output: `.artifacts/refactor/phase-7/console.txt`. |
| VisualTests build | Pass: `dotnet build Tests/Visual/Native.VisualTests.csproj -f net10.0 -p:TargetFrameworks=net10.0 --no-restore -p:UseSharedCompilation=false -p:NuGetAudit=false -m:1`; 0 warnings and 0 errors. |
| Visual checks | Pass: headless run, exit 0, 95 captures, no FAIL lines. Output: `.artifacts/refactor/phase-7/visual/`, log `.artifacts/refactor/phase-7/visual.txt`. |
| Visual parity | Pass: all 95 phase 7 PNGs match `.artifacts/refactor/phase-4.2/visual` by SHA256; 0 changed, missing or extra. |
| Text mapping | Pass: every literal text attribute at HEAD (299, in 27 files) maps to a `UiText` constant with the same value; no literal remains in those files. |
| Formatter | Pass: `dotnet format whitespace Native.Core/Native.Core.csproj --verify-no-changes --include Native.Core/Localization/UiText.cs` exit 0. |
| Line endings and size | Every touched file is CRLF. `UiText.cs` is 203 lines. `AlbumEditorPage.axaml` remains 340 lines (see above). |

## Phase 8A — xUnit console checks

Status: complete. The console checks run as xUnit tests in `Tests/Native.Core.Tests`, and the old console project is removed. Phase 8B (ViewModel and `PlaybackCoordinator` tests, AGENTS.md update) is not started.

Changes:

- `Tests/Native.Core.Tests/Native.Core.Tests.csproj` (namespace `Native.Core.Tests`) references `Native.Core` and uses `xunit.v3` 4.0.1, `Microsoft.NET.Test.Sdk` 18.10.1 and `xunit.runner.visualstudio` 4.0.0. These versions were already in the local NuGet cache. Restore succeeded without new downloads.
- `global.json` at `Native/` sets `"test": { "runner": "Microsoft.Testing.Platform" }`. The .NET 10 SDK needs it for `dotnet test` with xUnit v3. Without it, `dotnet test` stops with the VSTest error.
- `Scenarios/ScenarioFixture` runs one ordered multi-step scenario per test class. Each check is recorded by its former PASS message, and one `[Theory]` case per message asserts that the recorded check passed. This keeps the step order and the message names. Stateless checks (navigation, OIDC configuration, API contracts) are `[Fact]`s with xUnit `Assert` calls.
- Every printed PASS line (146 check lines, after the four banner lines) keeps its message as one test case. Upload batch, session state and session store checks ran silently before, so they now assert their own results, which adds 30 tests. One unconfigured-write check was added in the library store scenario. Total: 146 + 30 + 1 = 177.
- Four banner lines (Home summary, session summary, Native contract summary, upload batch summary) have no test of their own. Their checks are covered individually.
- Two messages now lack a dynamic suffix: `Signed-in initialization completes` and `Remote playback initializes with the catalog`. The error text is in the failure output instead.
- `AuthConfigEnvironment` captures and restores the five `MUSIFY_OIDC_*` variables. Only `AuthConfigTests` changes the process environment.
- `Tests/Visual` moved to `Tests/Native.VisualTests`. The depth is the same, so `../../Native.csproj` and the output paths are unchanged. The visual sources are unchanged.
- Removed: `Tests/Native.Tests.csproj`, `Tests/Program.cs`, and the 20 console check and support files they compiled. Their logic now lives in the `Tests/Native.Core.Tests` folders listed above.
- `Native.slnx` lists the two new test projects. `Native.Core/InternalsVisibleTo.cs` grants `Native.Core.Tests` instead of `Native.Tests`.
- `README.md` runs `dotnet test Tests/Native.Core.Tests/Native.Core.Tests.csproj` and the visual commands from `Tests/Native.VisualTests`. Earlier phase entries above keep the paths they were recorded with.

Test counts by area (177 tests, 0 failed, 0 skipped):

| Area | Tests |
| --- | --- |
| Navigation (facts and editor theories) | 15 |
| Profile view model | 12 |
| Home view model | 12 |
| Session state | 15 |
| Session store restore | 9 |
| Library store | 20 |
| Library cover writes | 4 |
| Album create | 4 |
| Account change during writes | 2 |
| Auth configuration | 19 |
| Auth redirect and PKCE | 10 |
| API contracts and listening progress | 11 |
| Remote queue | 8 |
| Workflows | 20 |
| Upload batch | 6 |
| Remote playback | 10 |

Files: 59 `.cs` files in `Tests/Native.Core.Tests` (all CRLF, one type per file, at most 300 lines). The largest is `Library/LibraryStoreFixture.cs` at 217 lines. `LibraryWriteChecks.cs` (366 lines) was split into `LibraryCoverWriteFixture`, `AlbumCreateFixture` and `AccountChangeWriteFixture`, each with its own test class.

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: `dotnet build Native.csproj -f net10.0 -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 errors, 2 warnings. |
| Android build | Pass: `dotnet build Native.csproj -f net10.0-android -p:UseSharedCompilation=false -p:RuntimeIdentifier=android-arm64 -p:AndroidSdkDirectory=../.tools/android-sdk -p:JavaSdkDirectory=../.tools/jdk-21 -p:NuGetAudit=false --no-incremental`; 0 errors, 3 warnings. No device or emulator was used. |
| xUnit tests | Pass: `dotnet test Tests/Native.Core.Tests/Native.Core.Tests.csproj`; total 177, passed 177, failed 0, 0 warnings in the test build. Output: `.artifacts/refactor/phase-8a/console.txt`. |
| VisualTests build | Pass: `dotnet build Tests/Native.VisualTests/Native.VisualTests.csproj -f net10.0 -p:TargetFrameworks=net10.0 --no-restore --no-incremental -p:UseSharedCompilation=false -p:NuGetAudit=false -m:1`; 0 errors. The 3 warnings come from the app project (CS8602 in `LibraryViewModel.cs`, AVLN3001 for `MainView.axaml` and `MainWindow.axaml`). |
| Visual checks | Pass: `dotnet run --project Tests/Native.VisualTests/Native.VisualTests.csproj -f net10.0 --no-build -- <absolute .artifacts/refactor/phase-8a/visual>`; exit 0, 95 captures, no FAIL lines. Output: `.artifacts/refactor/phase-8a/visual.txt`. |
| Visual parity | Pass: all 95 PNGs match `.artifacts/refactor/phase-4.2/visual` by SHA256; the diff is empty. Files: `.artifacts/refactor/phase-8a/ref-hashes.txt`, `new-hashes.txt`, `parity.txt`. |
| Formatter | Pass: `dotnet format whitespace` and `dotnet format style --verify-no-changes`, scoped to `Tests/Native.Core.Tests` and `Native.Core/InternalsVisibleTo.cs`, exit 0. |

## Phase 8B — ViewModel and PlaybackCoordinator tests, documentation

Status: complete. Phase 8 is closed with this entry. Nothing is committed. Three product gaps found by the new tests are recorded below as skipped tests; no product code changed in this phase.

Changes:

- Test harness in `Tests/Native.Core.Tests/Support`: `LibraryServer` (with `LibraryServer.Writes.cs`) is an in-memory Musify API with a request log, forced responses through `Intercept`, and stream gates. `ViewModelHost` wires the full view-model graph to it. `RecordingMediaPlayback` records engine commands and can hold playback or wait for a play count. `CoordinatorHarness` builds `PlaybackCoordinator` from its delegates. `LibrarySeed`, `TestUploads` and `ServerRequest` are small builders and records. `QueuedDispatcher` gains `RunPending()`.
- Playback tests in `Tests/Native.Core.Tests/Playback`: `ListenTrackerTests` (injected clock, exact values), `PlaybackCoordinatorLocalTests` (queue building, transport, shuffle, repeat, seek, volume), `PlaybackCoordinatorEngineTests` (engine reports, stream failures, pending-stream ordering, identity change), `PlaybackCoordinatorRemoteTests` (restore, takeover, start, conflicts, next, remove, move, select, checkpoints), `PlaybackCoordinatorDispatchTests` (dispatcher ordering, account reset, restore failures, polling start and stop), `PlaybackCoordinatorListenTests` (listen progress against the stream's listen ID), and `RemoteQueuePollingTests`. `CoordinatorRig` and `PlaybackSnapshotFactory` support them.
- View-model tests in `Tests/Native.Core.Tests/Features/<Feature>`: `Shell` (busy and error state), `Player`, `Queue`, `Favorites` (filter and numbering), `Music` (genre and status filters, empty states, delete confirmation), `Albums` (playlist targets and add messages), `Search` (`SearchResultsViewModel`: categories, caps, counts and empty states), `Collections` (`CollectionDetailViewModel`: filters, inline validation and saves, deletion), `Profile` (`UserProfilePageViewModel`: sections, counts, follow text), and `Editors` (`PlaylistEditorViewModel`, `AlbumEditorViewModel`, `TrackEditorViewModel`, `UploadViewModel`, `UploadBatchViewModel`, `UploadDraftEditorViewModel`). Failure paths are covered: server errors, zero-byte covers, rejected and thrown uploads, stale account responses, and a missing library album.
- `AGENTS.md` is rewritten for the current structure: folder responsibilities, the refactoring rules from the plan, test conventions and the shared doubles, and verification commands with acceptance criteria. Its folder table matches the repository, and it names the places that still differ (`Pages/`, `ViewModels/`).
- `README.md` gains a project-structure section, the build, test, format and Android commands, and a table of the VisualTests modes and what each writes or checks.
- Removed two empty folders left by earlier phases, `Components/` and `Presentation/`. They contained no files.

Test counts (the runner's totals):

| Run | Total | Passed | Failed | Skipped |
| --- | --- | --- | --- | --- |
| Phase 8A (before) | 177 | 177 | 0 | 0 |
| Phase 8B (after) | 360 | 357 | 0 | 3 |

The 183 new cases come from 32 new `.cs` files and one modified support file. The three skipped tests are the known gaps listed below. Each is a `[Fact(Skip = "Known gap: ...")]`, so it stays visible in the test run.

Bugs and gaps found by the tests (reported, not fixed):

1. Shuffle stops at the last queue position. `PlaybackCoordinator.PlayNextAsync` checks the end of the queue before the shuffle branch. With shuffle on and repeat off, Next from the last position stops playback instead of choosing another track. Fixing it changes shuffle's end-of-session behavior, so it needs a product decision. Test: `PlaybackCoordinatorLocalTests.ShuffleChoosesAnotherTrackEvenFromTheLastQueuePosition` (skipped).
2. A shared queue loses its position. For a queue owned by another device, `ApplyRemoteSnapshot` sets the snapshot position and then calls `_playback.Stop()`. The engine's stop report sets the displayed position back to 0, so the position shows 0:00. Test: `PlaybackCoordinatorRemoteTests.SharedQueueKeepsTheRemotePositionWhileNotOwned` (skipped).
3. A title over 200 characters shows "Ready" but is excluded from upload. `UploadDraftViewModel.Status` does not check the length that `IsReady` checks, so the draft appears ready while the count and the upload exclude it. A correct status needs new user-facing copy, so it is reported. Test: `UploadBatchViewModelTests.OverlongTitleIsNotReportedAsReady` (skipped).

Other findings from reading the code (not covered by a test):

- `AsyncRelayCommand.Execute` and `AsyncParameterCommand.Execute` are `async void` without error capture, which AGENTS.md forbids. An exception that escapes `_execute` would be raised on the UI context.
- The playlist dialog accepts names of any length, while the inline title edit in `CollectionDetailViewModel` enforces 50 characters. The two should share the rule.
- `AlbumEditorViewModel.SelectedSongsText` always says "songs" ("1 songs selected").
- `TrackEditorViewModel.SongPositionText` shows "Song 0 of N" when the row is not in `MyTracks`.
- Upload stages (`UploadBatchViewModel`, `UploadDraftViewModel`) are string literals ("Draft", "Processing", "Uploaded", "Error"), which breaks the enum rule.
- `LibraryViewModel.AddAlbumToPlaylistAsync` builds Spanish messages inline instead of through `UiText`. `FavoritesMetadataText` has no space after "songs·".
- Phase 4.5 said the `PlaybackCoordinator` partials each stayed under 300 lines. The main file is 502 lines, so that note was wrong.

Documented exceptions measured in this phase (`wc -l`, source files outside `Tests/` and `.artifacts/`):

| File | Lines | Limit | Note |
| --- | --- | --- | --- |
| `Native.Core/PlayBack/PlaybackCoordinator.cs` | 502 | 300 | Main file of the coordinator; partials are separate. Not split in this phase. |
| `Native.Core/ViewModels/MusifyViewModel.cs` | 478 | 250 | Composition root. It still owns sign-in, sign-out, account reset and initialization. |
| `Native.Core/PlayBack/RemoteQueueClient.cs` | 355 | 300 | Queue API client; not split in this phase. |
| `Native.Core/State/LibraryStore.cs` | 318 | 300 | Recorded in phase 4.3. |
| `Native.Core/Features/Library/LibraryViewModel.cs` | 314 | 250 | Recorded in phase 4.4. |

The VisualTests harness predates the limit and was not split: `Program.cs` 467, `ListAuditChecks.cs` 399, `VisualFixture.cs` 382, `AlbumContextChecks.cs` 347, `TextColorParityChecks.cs` 318, `LibraryProfileParityChecks.cs` 316.

Structural exceptions: `Pages/` still holds 12 screens. Seven source files contain private nested helper types, which the rules allow: `ListenTracker`, `FavoriteTrackOverrides`, `LibraryPageLoader`, `MacKeychainSessionStore`, `MusifyIcon`, `AvaloniaDialogService`, and `LibsecretSessionStore`. The phase 7 items remain open: dimension literals in views and user-visible C# strings.

Formatting: the 33 touched `.cs` files verify clean with `dotnet format whitespace` and `dotnet format style --verify-no-changes --include`. Two files that this phase did not touch still fail whitespace verification: `Tests/Native.Core.Tests/Session/SessionStateFixture.cs` (three findings) and `Tests/Native.Core.Tests/Contracts/MusifyApiContractTests.cs` (line-ending finding on line 1). Repository-wide formatting was not checked in this phase.

Validation results:

| Gate | Result |
| --- | --- |
| Desktop build | Pass: `dotnet build Native.csproj -f net10.0 -p:UseSharedCompilation=false -p:NuGetAudit=false`; 0 errors, 2 warnings. Log: `.artifacts/refactor/phase-8b/build-desktop.txt`. |
| Android build | Pass: `dotnet build Native.csproj -f net10.0-android -p:UseSharedCompilation=false -p:RuntimeIdentifier=android-arm64 -p:AndroidSdkDirectory=../.tools/android-sdk -p:JavaSdkDirectory=../.tools/jdk-21 -p:NuGetAudit=false --no-incremental`; 0 errors, 3 warnings. No device or emulator was used. Log: `build-android.txt`. |
| xUnit tests | Pass with 3 documented skips: `dotnet test Tests/Native.Core.Tests/Native.Core.Tests.csproj`; total 360, passed 357, failed 0, skipped 3. Log: `.artifacts/refactor/phase-8b/console.txt`. |
| VisualTests build | Pass: `dotnet build Tests/Native.VisualTests/Native.VisualTests.csproj -f net10.0 -p:TargetFrameworks=net10.0 --no-restore --no-incremental -p:UseSharedCompilation=false -p:NuGetAudit=false -m:1`; 0 errors, 3 warnings (from the app project). Log: `visual-build.txt`. |
| Visual checks | Pass: `dotnet run --project Tests/Native.VisualTests/Native.VisualTests.csproj -f net10.0 --no-build -- <absolute .artifacts/refactor/phase-8b/visual>`; exit 0, 95 PNG captures, no FAIL lines. Log: `visual.txt`. |
| Visual parity | Pass: all 95 PNGs match `.artifacts/refactor/phase-4.2/visual` by SHA256. Output: `.artifacts/refactor/phase-8b/parity.txt`. |
| Formatter | Pass for touched files: `dotnet format whitespace` and `dotnet format style` with `--verify-no-changes --include` over the 33 touched files; exit 0. Logs: `format-whitespace.txt`, `format-style.txt`, `touched-files.txt`. |
| Size and encoding | Pass: every touched `.cs` file is 300 lines or fewer, with CRLF line endings. The largest is `Playback/PlaybackCoordinatorRemoteTests.cs` at 288 lines. |

Refactor summary (phases 0 to 8):

- Phases 0 to 3: baseline, mechanical standardization, `Native.Core` separated from Avalonia, and `AppComposition`, typed navigation and UI services.
- Phase 4: `MusifyViewModel` moved into feature view models. It went from 1,861 lines to 478. Its remaining responsibilities are the exceptions listed above. Editors, playback (`PlaybackCoordinator`), player, queue and shell state each have their own type.
- Phase 5: code-behind is minimal in the migrated views, and layout rules moved into viewport classes and styles. Phase 5 is still open: the `CollectionDetailPage`, `UserProfilePage`, `HomePage` and `UploadPage` layouts, and an audit of `BottomNavigation`.
- Phase 6: `AuthenticationService` and `MusifyApiClient` were split into focused types.
- Phase 7: styles split per control and color literals replaced with tokens. Dimension literals in views and user-visible C# strings are open.
- Phase 8: console checks became xUnit tests (177 in 8A), and view models, `PlaybackCoordinator` and the documentation are covered in 8B (360 total, 3 documented skips).

What remains: the open Phase 5 page layouts and Phase 7 literals; the file-size exceptions listed above; the three skipped product gaps; the `async void` command handlers; the string upload stages; and device verification of Android playback, sign-in and release signing, which this environment could not perform.

## Repository reorganization

The solution is now grouped under `App/` and `Tests/`. The Avalonia project and its source folders moved from the repository root to `App/Native/`, so the former `App/` folder is `App/Native/App/`. `Native.Core` moved to `App/Native.Core/`, and the test projects stayed in `Tests/`. `Native.slnx` uses the `/App/` and `/Tests/` solution folders. The moves were made with `git mv` to keep file history.

Only path references changed: the `Native.Core` embedded settings file now comes from `App/Native/musify.settings.json` under the same resource name, the visual harness and icon check locate the app assets under `App/Native/Assets`, and the build and run commands in `AGENTS.md` and `README.md` use the new project paths. Phase entries above keep the paths they were written with.

## Namespace and folder reorganization

Folders now match their namespaces, and the large folders are grouped by area. All moves used `git mv`.

- `Native.Core/Models` is split into category folders: `PlayBack` (with `Operations`, `Contexts`, `Starts` and `Settings`), `Albums`, `Playlists`, `Tracks`, `Uploads`, `Users`, `Mixes` and `Shared`. `Native.Core/Mvvm` is now `Native.Core/Shared`.
- `Native.Core/Services` has `Navigation`, `Session`, `Authentication`, `Configuration` and `Ui` folders; `Services/GlobalUsings.cs` moved to the project root. `Native.Core/State` has `Library` and `Session` folders.
- `App/Native/Pages` is gone. Each screen moved to `App/Native/Features/<Feature>` under namespace `Native.Features.<Feature>`.
- `Tests/Native.Core.Tests`: `Playback` is now `PlayBack` (namespace `Native.Core.Tests.PlayBack`), and `Home` and `Profile` moved under `Features/`.

Only namespaces, `using` directives, XAML `x:Class` and `xmlns` values changed. No global usings were added.

Verification: `Native.Core`, desktop and Android app, and visual test builds succeed (desktop: 2 AVLN3001 warnings, as before). `Native.Core.Tests` reports 364 total, 361 passed, 3 skipped. The visual harness exits 0 with 95 PNG captures and no FAIL lines. Every `.cs` file under `App/Native.Core`, `App/Native` and `Tests/Native.Core.Tests` declares the namespace its folder implies, except `InternalsVisibleTo.cs`, which has no namespace. `Tests/Native.VisualTests` declares `Native.Tests.Visual` and was not changed here.

## Visual harness reorganization

`Tests/Native.VisualTests` now follows the same namespace and folder rules as the other projects. Namespaces are `Native.VisualTests` plus the folder path, and all moves used `git mv`. Behavior is unchanged: no check logic, thresholds, captured sizes or expected values were edited.

- `Program.cs` keeps the entry point, the mode dispatch and the output directory logic. The full route walk and the state captures moved to `Shell/RouteCaptureChecks.cs`, and the `text-raster` mode moved to `Controls/TextRasterChecks.cs`.
- `Support/VisualHarness.cs` holds the helpers that several checks shared: `Show`, `Close`, `Pump`, `WaitUntilIdle`, `Navigate`, `ClickTaggedButton` and `Capture`. Eighteen files use its `Pump`. `ListAuditChecks` and `ProfileAuditChecks` keep their own `Pump`, which omits the render-timer tick, so replacing it would change those checks.
- `FixturePlayback` moved out of `VisualFixture` into `Support/FixturePlayback.cs`. Tuples used as data were replaced by named records: `AlbumPlaylistWrite`, `ViewportSize`, `LivePageReplay.LiveResponse`, `ProgressTrackChecks.RepeatButtonPart`, and `VisualFixture`'s private `SearchSong`.
- `GlobalUsings.cs` imports the harness namespaces, so the check files reference each other without extra `using` lines.
- `icon-source-check.cjs` moved to `Scripts/`. Its native root is now `path.resolve(__dirname, '../../..')`, which resolves to the same `Native/` folder as before.
- Style fixes applied across the project: `is null`/`is not null` became `== null`/`!= null`; eleven private static fields in `VisualFixture` took the `_camelCase` names; positional booleans in calls became named arguments; one statement body that shared a line with its `if` moved to its own line; one line with several statements was split; the empty one-line accessors were expanded; and all `.cs` files use CRLF line endings.

Verification: the `Native.slnx` build has 0 errors. A non-incremental build reports the same warnings as the baseline: AVLN3001 (8), CS8602 (2), xUnit2029 (10) and xUnit2031 (2). `Native.Core.Tests` reports 364 total, 361 passed and 3 skipped. The full visual run exits 0 with 95 PNG and 95 JSON files, no FAIL lines, and the same file names and SHA256 hashes as the previous reference. The `icons`, `interactions` and `text-raster` modes each exit 0 with no FAIL lines. `icon-source-check.cjs` runs without `--write` and exits 0.

## Brace-delimited namespaces

The handwritten `.cs` files in `App/Native` (55), `App/Native.Core` (183), `Tests/Native.Core.Tests` (90) and `Tests/Native.VisualTests` (32) now declare namespaces with the brace form `namespace X { ... }` instead of the file-scoped `namespace X;`. Usings stay above the namespace, the body is indented one level, and each namespace still equals its folder path. `GlobalUsings.cs` and `InternalsVisibleTo.cs` have no namespace and are unchanged. `.editorconfig` now sets `csharp_style_namespace_declarations = block_scoped:warning`, and `AGENTS.md` requires the brace form.

The conversion changed only indentation and namespace syntax. Raw string literals (10 in six test files) were indented with their closing delimiter, so their values are unchanged. No verbatim string spans more than one line, so no string content was re-indented. Line endings and byte order marks were kept per file.
