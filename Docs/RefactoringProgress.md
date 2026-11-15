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

Status: complete; awaiting parent review.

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
