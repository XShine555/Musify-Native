# Native

Avalonia 12 client for Musify. Targets: desktop `net10.0` and Android `net10.0-android`.

## Scope

- Native is independent. `WebApp` is only a visual reference: no project or runtime dependency on it.
- Build only behavior and visual states backed by an existing design or an explicit request. Never invent API behavior, fake data, or unsupported actions.
- Keep shared screens platform-independent. Platform code stays in `Platforms/`.
- Root namespace: `Native`. Check the `.csproj` files before changing target frameworks or package versions.

## Structure

Solution `Native.slnx`:

- `App/Native`: Avalonia app (views, shell, platform startup).
- `App/Native.Core`: library without Avalonia (API client, auth, playback, state, view models).
- `Tests/Native.Core.Tests`: xUnit v3 tests for Core.
- `Tests/Native.VisualTests`: headless Avalonia harness that renders real views and writes review captures.

Dependencies point to Core. The app and the tests reference Core. Core references neither the app nor Avalonia.

`App/Native.Core`:

- `Api/`: HTTP client. `MusifyApiHttp` is the core, one `*Api` class per resource, `Contracts/` for wire types.
- `Auth/`: OIDC, PKCE, token endpoint, refresh-token store.
- `PlayBack/`: `PlaybackCoordinator`, `RemoteQueueClient`, `ListenTracker`, `IMediaPlayback`.
- `State/Library`, `State/Session`: library store and services, session leases.
- `Features/<Feature>/`: view models, one folder per screen.
- `ViewModels/`: shared view models. `MusifyViewModel` is the composition root.
- `Models/<Category>/`: records and enums.
- `Services/<Area>/`: interfaces and implementations (Navigation, Session, Authentication, Configuration, Ui).
- `Localization/`: `UiText`, all user-facing copy.

`App/Native`:

- `App/`: `App.axaml`, and `AppComposition.cs` (single `HttpClient`, service graph).
- `Shell/`: `MainView`, `MainWindow`, Avalonia implementations of the UI services.
- `Features/<Feature>/`: views, mirroring Core.
- `Shared/`: `Components/` (player bar, queue, navigation, rows, icons) and `Behaviors/` (viewport classes).
- `Platforms/Desktop`: `Program.cs`, LibVLC, DPAPI/Keychain/libsecret stores.
- `Platforms/Android`: `MainActivity`, media player, Keystore store, redirect flow.
- `Services/`, `PlayBack/`: factories that pick the platform implementation with `#if ANDROID`.
- `Styles/`: one file per control family. `Resources/`: design tokens. `Assets/`: fonts, icons, licenses.
- `Properties/`: `AndroidManifest.xml`, `launchSettings.example.json` (the local `launchSettings.json` is ignored).

Other: `docs/refactoring-progress.md` is the phase log with documented exceptions.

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

Follow the standard .NET and Microsoft conventions, which are the ones the wider ecosystem uses. No spaces in any name. Extensions are lowercase.

- .NET code, projects, and the files inside a .NET project (XAML, resources, embedded assets) use PascalCase, and a dot separates parts: `Native.Core.Tests`, `Features/Albums/AlbumsPage.axaml`. A C# file is named after its top-level type, and a folder matches its namespace segment.
- Non-code files and folders outside a .NET project (documentation, scripts, configuration) use lowercase `kebab-case`: `docs/refactoring-progress.md`, `Tests/Native.VisualTests/scripts/icon-source-check.cjs`.
- Names a tool or convention requires keep their form: `README.md`, `AGENTS.md`, `LICENSE`, `Dockerfile`, `appsettings.json`, `launchSettings.json`, `global.json`, `nuget.config`, `Directory.*.props`, `Native.slnx`, leading-dot names, `bin`, `obj`, and generated files.
- Rename with `git mv`; on Windows a case-only rename takes two steps.
- Existing files that do not follow this are renamed only when the task touches them, not in a repository-wide rename.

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

Pattern matching is not allowed to compare values or `null`. Compare with `==` and `!=`, join with `&&` and `||`, and group with parentheses.

Forbidden: `is null`, `is not null`, `is A or B`, `is not (A or B)`, `is { } x`, and constant, property, and relational patterns.

Allowed, and required for type checks: a type pattern that declares the converted variable, for a generic `T` or a known type: `is T value`, `is not T value`, `is Track track`, `is not Track track`. Use `is T` or `is not T` without a variable when you only need the check. Never use `as` plus a null check for a type check.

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

// Wrong: type check with as and null
var person = value as Person;
if (person == null)
    return;

// Right: type check with a declared variable
if (value is not Person person)
    return;

if (item is Track track)
    Play(track);
```

Group mixed conditions with parentheses:

```csharp
if (command.Type != OperationType.Start
    && command.Type != OperationType.TakeOver
    && state.ActiveDeviceId != command.DeviceId)
    return Error.Conflict(description: "Another device owns the operation.");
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

## Architecture rules

- Code-behind: view initialization and purely visual behavior only. Filtering, validation, saving, and state go in view models.
- Core view models and services have no Avalonia types. Compose child view models from the parent, not in views.
- Views never own credentials, endpoints, or persistence. Create services, the `HttpClient`, and loggers in `AppComposition`.
- Logging: classes receive `ILogger<T>` (Core references only the abstractions). `AppComposition` owns the `ILoggerFactory` (Debug provider) and disposes it. Never use `Debug.WriteLine`.
- Navigate with `INavigationService.Navigate(NativeRoute.X)`, never with route strings.
- Reach dialogs, file pickers, and the dispatcher through their interfaces.
- Closed values are enums (`PlaylistVisibility`, `PlaybackRepeatMode`). Convert API strings at the boundary.
- Do not add forwarding-only layers, duplicated models, or view models that mix unrelated features.

## API client

- One `*Api` class per backend resource over `MusifyApiHttp`. Name operations after the backend (`ChangePlaylistAsync`).
- `PUT` sends every editable field. `null` on an optional field clears it. A sub-resource such as an image uses its own `PATCH`.
- Register every request and response type in `MusifyJsonContext`. No reflection-based serialization.
- User ids are strings at the HTTP boundary.
- When the backend contract changes, update models, API classes, the test server, and tests in the same change.

## UI, XAML, and themes

- Every user-visible string is in `UiText`, referenced from XAML with `x:Static`.
- Colors, spacing, sizes, and radii come from `Musify.*` tokens in `Resources/`. A new literal needs a review note.
- Mirror design values from `WebApp/Src/lib/theme/tokens.css` and `component-tokens.css` into the XAML resources by hand. Keep the projects buildable alone.
- Theme colors go in `ResourceDictionary.ThemeDictionaries` (`Light`, `Dark`, `Default`) and are read with `DynamicResource`. Use `StaticResource` only for values that do not change with the theme.
- Keep `FluentTheme`. Use resource overrides and narrow selectors, not new control templates.
- Font: Avalonia's bundled Inter. Avalonia 12 does not support variable fonts, so do not use WebApp's variable DM Sans.
- Package fonts, images, and assets as Avalonia resources (`avares://`). Do not fetch visual assets from the network.
- `AvaloniaUseCompiledBindingsByDefault` is on. Set an accurate `x:DataType` on every view. Do not weaken bindings to silence errors.
- Reusable styles go in `Styles/`. Do not duplicate a token that already exists.
- Width-dependent layout uses viewport classes and styles, not `UpdateResponsiveLayout` methods.
- Keep keyboard navigation, visible focus, accessible names, and layouts that fit desktop and phone.
- Use Avalonia 12 APIs and the installed package versions. Check the docs before using another version's behavior.

## Platforms

- Android types live in `Platforms/Android`, desktop types in `Platforms/Desktop`. `Native.csproj` excludes the other platform's sources (and `Program.cs` from Android).
- Shared views and view models never check the platform. Shared XAML never uses a platform-only control, unless it is isolated behind a platform view or service.
- Condition target-specific package references and compile items on the target framework.
- A desktop build does not verify Android. The Android build needs a configured Android SDK.

## Native tests

- Tests are in `Tests/Native.Core.Tests` and run on the Microsoft Testing Platform (`global.json`).
- Every new view model or service behavior gets a test. One behavior per `[Fact]`; `[Theory]` for tables. Name: `BlankNameIsRejectedBeforeAnyRequest`.
- Tests are Avalonia-free and deterministic. Wait with gates, not real time: `TaskCompletionSource` holds (`LibraryServer.StreamGates`, `RecordingMediaPlayback.PlayGate`), `WaitForPlayCountAsync`, `QueuedDispatcher.RunPending()`, the injected clock of `ListenTracker`.
- Use the doubles in `Support/` first: `LibraryServer` (in-memory API, logs `Requests`, `Intercept` forces a response), `ViewModelHost`, `CoordinatorRig`, `CoordinatorHarness`, `RecordingMediaPlayback`, `TestUploadServer`, `TestAuthentication`, `TestData`, `LibrarySeed`, `TestUploads`.
- New tests use plain `[Fact]`s. Older tests keep the `ScenarioFixture` pattern.
- Exception: the visual harness (`Tests/Native.VisualTests`) drives Avalonia from one UI thread, so `HarnessTaskExtensions` may block on a task. Do not copy that pattern elsewhere.
- Mirror the source layout: `Features/<Feature>/`, `PlayBack/`.
- A known product gap is `[Fact(Skip = "Known gap: ...")]` and is listed in the progress doc. Never encode a bug as expected behavior.

## Verification

- Before finishing, run `dotnet format whitespace --verify-no-changes` and `dotnet format style --severity warn --verify-no-changes` on `Native.slnx`, build Core, the desktop app, Core.Tests and VisualTests, and run `Native.Core.Tests` and the headless visual harness (it fails on any `FAIL` line).
- Build the Android target too when an Android SDK is found (`AndroidSdkDirectory`, `ANDROID_SDK_ROOT`, `ANDROID_HOME`, or `../.tools/android-sdk`).
- Focused commands:
  - `dotnet build App/Native/Native.csproj -f net10.0`
  - `dotnet build App/Native/Native.csproj -f net10.0-android -p:AndroidSdkDirectory=../../../.tools/android-sdk -p:JavaSdkDirectory=../../../.tools/jdk-21` (add `-p:RuntimeIdentifier=android-arm64` when no device is attached)
  - `dotnet test Tests/Native.Core.Tests/Native.Core.Tests.csproj`
  - `dotnet run --project Tests/Native.VisualTests/Native.VisualTests.csproj -f net10.0 -- <absolute output dir>` (modes in the README)
- A change is done when: both targets build with 0 errors, Core tests pass (skips match known gaps), touched `.cs` files pass `dotnet format`, and, for refactors, the visual harness SHA256 matches the previous reference.
- Documentation-only changes need no rebuild. Do not commit build artifacts.
- Say which target you built, and separate a local build from a device test or a real-service check.

## Version control

- No AI `Co-Authored-By` trailer or other AI attribution in commits or pull requests.
- Commit messages in English, one logical change per commit.
- Never bypass hooks or verification (`--no-verify`).
- Touch only files that belong to the task. Leave unrelated modified files unstaged.
