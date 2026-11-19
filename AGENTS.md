# Native application conventions

These instructions apply to the Native project. Keep the application clear, accessible, and maintainable across its Avalonia desktop and Android targets.

## Project scope

- Native is the cross-platform Musify client built with Avalonia 12 and .NET 10. Check `App/Native/Native.csproj` and `App/Native.Core/Native.Core.csproj` before changing target frameworks or package versions.
- Keep shared screens platform-independent where possible. Put platform startup and integration in the existing platform-specific files instead of spreading platform checks through views.
- Treat `WebApp` as a visual and product reference only. Native owns its XAML, resources, assets, and release configuration; do not add a project or runtime dependency on WebApp.
- Implement only product behavior and visual states supported by an existing design or an explicit user request. Do not invent API behavior, placeholder data presented as real data, or unsupported actions.
- Use the existing `Native` root namespace. The code rules below describe naming, language, and comments.

## Solution structure

The solution (`Native.slnx`) has four projects:

| Project | Target | Role |
| --- | --- | --- |
| `App/Native/Native.csproj` | `net10.0` (desktop) and `net10.0-android` | Avalonia application: views, shell, platform startup. |
| `App/Native.Core/Native.Core.csproj` | `net10.0` | Library without Avalonia: API client, authentication, playback, state, and view models. |
| `Tests/Native.Core.Tests` | `net10.0` | xUnit v3 tests for `Native.Core`, with no Avalonia dependency. |
| `Tests/Native.VisualTests` | `net10.0` | Headless Avalonia harness that renders real views and writes review captures. |

The solution groups the projects into solution folders: `/App/` holds the app and `Native.Core`, and `/Tests/` holds both test projects.

Dependencies point toward `Native.Core`. The app references it; the tests reference it; `Native.Core` references neither the app nor Avalonia.

### Folders and responsibilities

| Location | Responsibility |
| --- | --- |
| `App/Native.Core/Api` | Musify HTTP client. `MusifyApiHttp` is the shared core; `TracksApi`, `PlaylistsApi`, `AlbumsApi`, `UsersApi`, `ListeningApi`, and `UploadsApi` hold one resource each; `Contracts/` holds wire types. `MusifyApiClient` aggregates them. |
| `App/Native.Core/Auth` | OIDC discovery, PKCE, authorization callbacks, the token endpoint, user info, and the refresh-token store. `AuthenticationService` composes them. |
| `App/Native.Core/PlayBack` | `PlaybackCoordinator` (local and remote playback, snapshots, polling, checkpoints; split across `.Remote.cs` and `.Snapshot.cs`), `RemoteQueueClient` (versioned queue API), `ListenTracker`, and `IMediaPlayback`. |
| `App/Native.Core/State/Library` | `LibraryStore`, the library read and write services, and the album, playlist and track library services with their result types. |
| `App/Native.Core/State/Session` | `SessionState` (account generation, leases, cancellation on account change), `SessionLease`, and `SessionChange`. |
| `App/Native.Core/Features/<Feature>` | View models for one screen or feature each: `Albums`, `Collections`, `Editors`, `Favorites`, `Home`, `Library`, `Music`, `Player`, `Profile`, `Queue`, `Search`, `Shell`. |
| `App/Native.Core/ViewModels` | Shared row and collection view models (`TrackViewModel`, `CollectionViewModel`, `SearchViewModel`, upload batch and draft) and `MusifyViewModel`, the composition root that creates the feature view models. |
| `App/Native.Core/Shared` | Command primitives (`AsyncRelayCommand`, `AsyncParameterCommand`) and `CollectionOps`. |
| `App/Native.Core/Models/<Category>` | Domain records and enums, one folder per category: `PlayBack/` (with `Operations/`, `Contexts/`, `Starts/` and `Settings/`), `Albums/`, `Playlists/`, `Tracks/`, `Uploads/`, `Users/`, `Mixes/`, and `Shared/` (`Page`). |
| `App/Native.Core/Services/<Area>` | Service interfaces and their implementations, one folder per area: `Navigation/` (`INavigationService`, `NavigationService`, `NativeRoute`), `Session/` (session stores and session abstractions), `Authentication/` (redirect flow, `NativeAuthOptions`), `Configuration/` (`NativeConfiguration`), and `Ui/` (dialogs, file picker, dispatcher). |
| `App/Native.Core/Localization`, `GlobalUsings.cs` | `UiText` for user-facing copy, and the project-wide global usings. |
| `App/Native/` | `Native.csproj`, `App.manifest`, `GlobalUsings.cs`, and `Musify.Settings.json`, which `Native.Core` embeds as its settings resource. |
| `App/Native/App/` | `App.axaml` and `App.axaml.cs` for application resources and theme setup; `AppComposition.cs` builds the single `HttpClient` and the service graph. |
| `App/Native/Shell/` | `MainView` (shared, platform-neutral composition and minimal initialization, with partials for navigation and the track editor), `MainWindow` (desktop window behavior), and the Avalonia implementations of the UI services in `Shell/Services`. |
| `App/Native/Features/<Feature>` | Feature views, mirroring `Native.Core/Features`: `Albums`, `Collections`, `Editors` (album, playlist, track editors and upload), `Explore`, `Favorites`, `Home`, `Library`, `Music`, `Player` (now playing), `Profile`, and `Search`. |
| `App/Native/Shared/` | Reusable presentation: `Components/` (player bar, queue panel, top, side and bottom navigation, song row, artwork, icons, empty state, confirmation, account panel) and `Behaviors/` (viewport classes). |
| `App/Native/Platforms/Desktop`, `App/Native/Platforms/Android` | Platform-only code. Desktop: `Program.cs`, LibVLC playback, and the DPAPI, Keychain and libsecret session stores. Android: `MainActivity`, `MainApplication`, the platform media player, the Keystore session store, and the redirect flow. |
| `App/Native/Services/`, `App/Native/PlayBack/` (root) | Factories that choose the platform implementation with `#if ANDROID`. Views and view models never make that choice. |
| `App/Native/Styles/` | Reusable Avalonia styles, one file per control family. |
| `App/Native/Resources/` | Design tokens: `PrimitiveColors`, `Colors` with `Colors.Light` and `Colors.Dark`, `Brushes`, `Dimensions`, and `Typography`. |
| `App/Native/Assets/` | Packaged fonts, icons, and their licenses, included as Avalonia resources. |
| `App/Native/Properties/` | `AndroidManifest.xml` and `launchSettings.example.json`. The local `launchSettings.json` is ignored. |
| `Tests/Native.Core.Tests` | xUnit tests (see Test conventions). |
| `Tests/Native.VisualTests` | Headless visual and interaction harness (see README). `Program.cs` dispatches the modes; `Support/` holds the fixture, shared harness helpers and live replay; `Features/<Feature>/`, `Shell/`, `Controls/` and `Platforms/Desktop/` hold the checks; `Scripts/` holds `IconSourceCheck.cjs`. |
| `Docs/` | `RefactoringProgress.md`, the phase log including documented exceptions. |

- Keep presentation in XAML and keep code-behind focused on view initialization and genuinely view-specific event handling. Put domain rules, validation, filtering, saving, and substantial asynchronous workflows in view models or services.
- Create files and abstractions for a real responsibility or reuse. Avoid forwarding-only layers, duplicated models, and large view models that combine unrelated features.
- Keep dependencies flowing toward application and domain services. Views should not own credentials, endpoint configuration, or persistence details.

## Code rules

Apply to new and touched code only. Generated code (EF migrations, API clients) is never edited by hand. Do not start repository-wide rewrites unless the task asks.

### General

- Write all technical text in English: code, comments, docs, logs, errors, commit messages. Use `-`, never the em dash.
- One responsibility per method and file. No empty scaffolding, no layers that only forward calls.
- Descriptive names. Booleans read as conditions (`isLoading`). Add units (`timeoutMilliseconds`, `sizeBytes`). Name meaningful limits (`MaxRetries`), not trivial literals.
- Return early on invalid input. Do not mutate arguments unless that is the method's job.
- Handle errors at the right layer and keep the detail. Never catch only to ignore, and never return empty data for a failure.
- Comment only a decision, constraint, or workaround the code cannot show. Never narrate the next line.
- Never commit secrets, keys, tokens, `.env` files, or real connection strings. Never log credentials.

### Paths

Every folder and file name is PascalCase with a lowercase extension: `Docs/Architecture.md`, `Scripts/Verify.sh`, `Musify.Api.Tests/PlaylistServiceTests.cs`. No hyphens, underscores, or spaces. A dot separates parts (`Api.Tests`).

Exceptions: names a tool requires (`README.md`, `AGENTS.md`, `LICENSE`, `Dockerfile`, `compose.yml`, `appsettings.json`, `launchSettings.json`, `global.json`, `nuget.config`, `Directory.*.props`, leading-dot names, `bin`, `obj`) and generated files. Rename with `git mv`; on Windows a case-only rename takes two steps.

### Naming

| Element | Style | Example |
| --- | --- | --- |
| Types, namespaces, methods, properties, events, enum members, constants | `PascalCase` | `TrackRepository` |
| Parameters, locals | `camelCase` | `trackId` |
| Private or internal fields | `_camelCase` | `_trackRepository` |
| Positional record parameters | `PascalCase` | `record Track(Guid Id, string Title)` |
| Enums | singular; flags plural | `OperationType`, `Permissions` |

Name event handlers `OnXClicked`. Pass boolean arguments by name: `GetUrlAsync(key, preventOverwrite: true, cancellationToken)`.

### Files

- Brace-delimited namespaces (`namespace X { }`), never file-scoped. The namespace equals the folder path.
- One top-level type per file, named after the file. Enums, records, DTOs, and interfaces get their own files. A private helper or test double may stay with its only consumer.
- Order `using` as `System`, packages, project. Remove unused ones.

### Data modeling

- Required data is non-nullable. Nullable reference types are on, warnings are errors, and `!` is never used to silence them.
- `null` means real absence (no current entry, lookup found nothing). Never use empty GUIDs, empty strings, or fake objects instead.
- One payload per operation, not one type with many optional fields. Use a small envelope plus specific payloads (`Start`, `Seek`, `SetPlaying`).
- A closed set (`Type`, `Mode`, state, source) is an enum, never a string. One enum per concept, one file each, `Unknown = 0` first. Validate enum values from clients, and keep wire values when replacing a string contract.
- Use a `record`, not a tuple.

```csharp
ErrorOr<Success> result = command.Type switch
{
    OperationType.Start => Start(state, command),
    OperationType.TakeOver => TakeOver(state, command.DeviceId),
    _ => Error.Validation(description: "Unknown operation type.")
};
```

### Conditions

Pattern matching is not allowed in conditions: no `is`, `is not`, `is null`, `is A or B`, `is { } x`, or type, property, and relational patterns. Compare with `==` and `!=`, join with `&&` and `||`, and group with parentheses. For a type check use a cast, or `as` plus a `null` comparison.

```csharp
// Wrong
if (_collection?.Playlist is not { } playlist)
    return;

if (command.Type is OperationType.Start or OperationType.TakeOver)
    Run(command);

// Right
var playlist = _collection?.Playlist;
if (playlist == null)
    return;

if (command.Type == OperationType.Start || command.Type == OperationType.TakeOver)
    Run(command);
```

### Statements and blocks

- The body never shares a line with its header. One statement goes on the next line without braces; several use a block.
- One blank line between members of a type (interfaces too).
- One blank line between steps of a method: read input, validate, load, check, change, save, return. Keep one step's statements together. Blank line after a closing `}` when code follows, and after a guard clause.
- One statement per line. Wrap lines over about 120 characters, one argument per line.
- No target-typed `new()` (`var tracks = new List<Track>();`). Omit `private`.
- Reread each touched method as a whole. A formatter does not decide the blocks.

```csharp
// Wrong
if (item == null) return Error.NotFound();
item.Title = command.Title; await database.SaveChangesAsync(cancellationToken);
return Result.Success;

// Right
if (item == null)
    return Error.NotFound();

item.Title = command.Title;

await database.SaveChangesAsync(cancellationToken);

return Result.Success;
```

### Parameters

- No optional parameters. No nullable parameter when a plain value means "none" (`double previewSeconds`, pass `0`).
- `CancellationToken` is always required, never `= default`, and passed through every async call.

### Async

- No `.Result`, `.Wait()`, or `.GetAwaiter().GetResult()`. No unowned fire-and-forget.
- No `async void`, except where the signature forces it (event handler, `ICommand.Execute`). Then catch and report every exception inside.
- No `ConfigureAwait(false)` by default. Read time through `TimeProvider`, not `DateTime.Now` or `UtcNow`.

### Dependencies and logging

- Constructor injection. No service locators or mutable static singletons.
- Log with `ILogger<T>` and named placeholders (`"Playlist {PlaylistId} not found"`), never interpolation. Levels: `Debug` for development detail, `Information` for significant events, `Warning` for recoverable problems, `Error` (with the exception) for failures the user sees or data loss. Never log secrets. No `Console.WriteLine` or `Debug.WriteLine`.

### Tests

- Same rules as production code. xUnit: `[Fact]` for one behavior, `[Theory]` with `[InlineData]` for a table. Name methods as a sentence: `Rename_ReturnsForbidden_WhenUserIsNotOwner`.
- Deterministic: no `Thread.Sleep`, no real network outside explicit integration tests.

## Refactoring rules

These rules keep new code from drifting back toward the previous monolithic layout.

| Rule | Limit or convention |
| --- | --- |
| Namespaces | The namespace equals the folder path under the project root namespace (`Native.Core.Features.Albums` for `App/Native.Core/Features/Albums`; `Native.Shell` for `App/Native/Shell/`). Test namespaces follow the same pattern under `Native.Core.Tests`, and the visual harness uses `Native.VisualTests` with its folders. |
| Code-behind | View initialization and purely visual behavior only. Filtering, validation, saving, and state belong in view models. |
| Navigation | Typed routes: `INavigationService.Navigate(NativeRoute.X)`. Never pass route names as strings. |
| Closed values | Enums, not strings (`PlaylistVisibility`, `MusicStatusFilter`, `CollectionMetadataField`, `MetadataSaveOutcome`, `PlaybackRepeatMode`). Convert API wire strings at the boundary. |
| XAML values | Colors, margins, and sizes come from `Musify.*` tokens in `Resources/`. A new literal in a view or style needs a review note. |
| Platform boundary | Android-only types live in `Platforms/Android`; desktop-only types live in `Platforms/Desktop`. `App/Native/Native.csproj` excludes the other platform's sources. Shared XAML must not depend on a platform-only control. |

## Native code rules

### API client and contracts

- Keep one `*Api` class per backend resource on top of `MusifyApiHttp`. Name operations after the backend operation (`ChangePlaylistAsync`, `ChangePlaylistImageAsync`).
- A `PUT` request sends every editable field. `null` on an optional field clears the stored value. Changing only a sub-resource, such as an image, uses its own `PATCH` route.
- Register every request and response type in `MusifyJsonContext`. Do not use reflection-based serialization.
- Treat user identifiers at the HTTP boundary as strings.
- When the backend contract changes, update the models, the API classes, the test server, and the tests in the same change.

### View models and state

- Put filtering, sorting, validation, form state, derived text, and save flows in view models. Code-behind handles view initialization and purely visual behavior only.
- Keep view models and services in `Native.Core` free of Avalonia types.
- Compose child view models from their parent instead of creating them in views.

### User-visible text and styling

- Define every user-visible string in `UiText`, including messages produced by view models, and reference it from XAML with `x:Static`.
- Take colors, spacing, sizes, and radii from `Musify.*` tokens. Use literals only for one-off geometry or values derived from measured size.
- Express width-dependent layout with the viewport classes and styles, not with imperative `UpdateResponsiveLayout` methods.

### Navigation, composition, and logging

- Navigate only through the typed routes of `INavigationService`, never with route strings.
- Reach dialogs, file pickers, and the UI dispatcher through their interfaces.
- Create services, the single `HttpClient`, and the `ILogger<T>` instances in `AppComposition`. Views do not construct services.

## Design system and themes

- Mirror shared Musify design values from `WebApp/src/lib/theme/tokens.css` and `component-tokens.css` into Native's typed XAML resources. Keep the projects independently buildable and update corresponding tokens deliberately when the design system changes.
- Keep primitive colors and semantic palette brushes in `Resources/`. Keep spacing, sizes, radii, and focus dimensions separate from typography. Use descriptive `Musify.*` resource keys and avoid unexplained literals in reusable styles and views.
- Put theme-specific colors in `ResourceDictionary.ThemeDictionaries` for `Light`, `Dark`, and a suitable `Default` fallback. Reference theme-dependent resources with `DynamicResource` so they follow the active theme. Use `StaticResource` only for values that do not change with the theme.
- Retain `FluentTheme` as the platform control foundation. Prefer application-owned resource overrides and narrow selectors over replacing Fluent control templates or restyling every control globally.
- The app currently registers Avalonia's bundled Inter font. Avalonia 12 does not support variable font files, so do not reference the WebApp's variable DM Sans asset as though it were a supported embedded font. Use an available static font asset if a future design requirement calls for another family.
- Package local fonts, images, and other runtime assets as Avalonia resources and reference them through Avalonia asset URIs. Do not fetch visual assets from the network at runtime unless the feature explicitly requires remote content.

## Avalonia and XAML

- `AvaloniaUseCompiledBindingsByDefault` is enabled. Declare an accurate `x:DataType` on views that use compiled bindings; do not weaken binding checks to silence errors.
- Keep reusable styles in `Styles/` and token dictionaries in `Resources/`. Do not duplicate a token in a view or style when an application resource already expresses it.
- Preserve native keyboard navigation, visible focus, accessible names and semantics, and layouts that adapt to desktop and phone-sized surfaces.
- Follow Avalonia 12 APIs and installed package versions. Check the existing project and official documentation before relying on behavior from another Avalonia version.

## Platform boundaries

- The desktop target is `net10.0`; the Android target is `net10.0-android`. Keep target-specific package references and compile items conditioned on the matching target framework.
- Keep Android and desktop specifics in `Platforms/Android` and `Platforms/Desktop`. Shared views and view models do not check the platform. Android types belong in Android-specific sources.
- Keep those sources excluded from the desktop target, and keep `Program.cs` excluded from Android as configured in `App/Native/Native.csproj`.
- Shared XAML must not depend on an Android-only or desktop-only control unless the difference is isolated behind a deliberate platform-specific view or service.
- A successful desktop build does not verify the Android target. Android builds require an installed and configured Android SDK.

## Test conventions

Tests live in `Tests/Native.Core.Tests` and run on the Microsoft Testing Platform (`global.json` at the repository root selects it).

- Follow the C# test rules above. Name methods with a short English sentence describing the behavior, such as `BlankNameIsRejectedBeforeAnyRequest`. Core tests do not depend on Avalonia or the real network, and every new view model or service behavior comes with a test. Prefer one behavior per `[Fact]` and `[Theory]` for tables of cases.
- Tests are Avalonia-free and deterministic. Use the gates that exist instead of waiting on real time: `TaskCompletionSource` holds (`LibraryServer.StreamGates`, `RecordingMediaPlayback.PlayGate`), `RecordingMediaPlayback.WaitForPlayCountAsync`, `QueuedDispatcher.RunPending()`, and the injected clock of `ListenTracker`. A test that depends on wall-clock time must assert only what that time cannot change.
- Use the shared doubles in `Support/` before writing new ones:
  - `LibraryServer` is an in-memory Musify API. Its collections are plain lists, every request is logged in `Requests`, and `Intercept` forces any response.
  - `ViewModelHost` wires the full view-model graph to a `LibraryServer` and `InitializeAsync()` loads the library.
  - `CoordinatorRig` and `CoordinatorHarness` build a `PlaybackCoordinator` directly, with an optional scripted remote queue (`RemoteQueueHandler` and `PlaybackSnapshotFactory`).
  - `RecordingMediaPlayback` records engine commands and reports state; `TestUploadServer` is a loopback storage target for picture and audio uploads.
  - `TestAuthentication`, `TestData`, `LibrarySeed` (library rows with a status and genres), and `TestUploads` (picker results, including zero-byte files) build the inputs.
- The phase 8A `ScenarioFixture` pattern (one ordered multi-step scenario per class, one `[Theory]` case per recorded check) remains in the older tests. New tests use plain `[Fact]`s.
- Mirror the source layout: view-model tests go in `Features/<Feature>/` (`Home` and `Profile` included), playback tests in `PlayBack/`, and existing areas keep their folder names.
- A known product gap is documented in code as `[Fact(Skip = "Known gap: ...")]` and must also appear in the progress document. Do not encode a known bug as expected behavior.

## Verification and delivery

Run these from the repository root (`Native/`).

- Run `bash Scripts/Verify.sh` before finishing a change.
- The script runs, in order, and reports every failed step at the end: `dotnet format whitespace` and `dotnet format style --severity warn` with `--verify-no-changes` on `Native.slnx`; builds of `Native.Core`, the desktop app (`net10.0`), `Native.Core.Tests` and `Native.VisualTests`; the Android build only when an Android SDK is found (`AndroidSdkDirectory`, `ANDROID_SDK_ROOT`, `ANDROID_HOME`, or `../.tools/android-sdk`), and skipped otherwise; `Native.Core.Tests`; and the headless visual harness, which fails on any `FAIL` line.
- The individual commands below remain available for focused runs.
- Desktop build: `dotnet build App/Native/Native.csproj -f net10.0`
- Android build: `dotnet build App/Native/Native.csproj -f net10.0-android -p:AndroidSdkDirectory=../../../.tools/android-sdk -p:JavaSdkDirectory=../../../.tools/jdk-21`. Add `-p:RuntimeIdentifier=android-arm64` when no device is attached, so the build does not query ADB.
- Core tests: `dotnet test Tests/Native.Core.Tests/Native.Core.Tests.csproj`
- Visual harness: `dotnet run --project Tests/Native.VisualTests/Native.VisualTests.csproj -f net10.0 -- <absolute output directory>` (modes are listed in the README).
- Formatting: run `dotnet format whitespace` and `dotnet format style` with `--verify-no-changes` against the project that owns each touched file (`App/Native/Native.csproj`, `App/Native.Core/Native.Core.csproj`, or the test project), limited with `--include`. The repository is not yet clean repo-wide; see Phase 8B.

Acceptance criteria for a change:

1. Both app targets build with 0 errors.
2. `Native.Core.Tests` passes with 0 failures. Skipped tests must match the documented known gaps.
3. For refactoring-only changes, the visual harness output matches the previous reference by SHA256.
4. Touched `.cs` files pass `dotnet format` verification.

- For documentation-only changes, review the content and Markdown formatting; an application rebuild is not required.
- Do not commit build artifacts.
- Report which target was built, and distinguish local build verification from testing on a device or validating a real service.

## Version control

- Do not add an AI `Co-Authored-By` trailer, or any other AI attribution line, to commit messages or pull request descriptions. Commits carry only the human author.
- Write commit messages in English. Make one logical change per commit.
- Do not bypass hooks or verification (for example `--no-verify`).
- Change only files that belong to the task. Leave unrelated modified files untouched and unstaged.
