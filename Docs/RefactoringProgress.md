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

Status: complete; awaiting parent review.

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
