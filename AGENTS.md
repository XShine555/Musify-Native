# Native application conventions

These instructions apply to the Native project. Keep the application clear, accessible, and maintainable across its Avalonia desktop and Android targets.

## Project scope

- Native is the cross-platform Musify client built with Avalonia 12 and .NET 10. Check `App/Native/Native.csproj` and `App/Native.Core/Native.Core.csproj` before changing target frameworks or package versions.
- Keep shared screens platform-independent where possible. Put platform startup and integration in the existing platform-specific files instead of spreading platform checks through views.
- Treat `WebApp` as a visual and product reference only. Native owns its XAML, resources, assets, and release configuration; do not add a project or runtime dependency on WebApp.
- Implement only product behavior and visual states supported by an existing design or an explicit user request. Do not invent API behavior, placeholder data presented as real data, or unsupported actions.

## Language and naming

- Write technical documentation, identifiers, comments, and developer-facing diagnostics in English. User-facing copy follows the product's localization requirements.
- Follow [Microsoft's C# identifier naming conventions](https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/identifier-names):
  use `PascalCase` for types and members, `camelCase` for parameters and local
  variables, `_camelCase` for private or internal non-constant fields, and
  `PascalCase` for constants. Keep properties in
  `PascalCase`; the underscore prefix is for fields, not properties.
- Use the existing `Native` namespace and clear names that describe purpose and units where applicable. Apply naming rules to new and touched handwritten C# code; do not mass-rename unrelated or generated code.
- Keep comments focused on constraints and decisions that are not clear from the code.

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
| `App/Native/` | `Native.csproj`, `app.manifest`, `GlobalUsings.cs`, and `musify.settings.json`, which `Native.Core` embeds as its settings resource. |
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
| `Tests/Native.VisualTests` | Headless visual and interaction harness (see README). `Program.cs` dispatches the modes; `Support/` holds the fixture, shared harness helpers and live replay; `Features/<Feature>/`, `Shell/`, `Controls/` and `Platforms/Desktop/` hold the checks; `Scripts/` holds `icon-source-check.cjs`. |
| `Docs/` | `RefactoringProgress.md`, the phase log including documented exceptions. |

- Keep presentation in XAML and keep code-behind focused on view initialization and genuinely view-specific event handling. Put domain rules, validation, filtering, saving, and substantial asynchronous workflows in view models or services.
- Create files and abstractions for a real responsibility or reuse. Avoid forwarding-only layers, duplicated models, and large view models that combine unrelated features.
- Keep dependencies flowing toward application and domain services. Views should not own credentials, endpoint configuration, or persistence details.

## Refactoring rules

These rules keep new code from drifting back toward the previous monolithic layout.

| Rule | Limit or convention |
| --- | --- |
| Namespaces | Declare with traditional brace-delimited syntax (`namespace X { ... }`), never file-scoped `namespace X;`. The namespace equals the folder path under the project root namespace (`Native.Core.Features.Albums` for `App/Native.Core/Features/Albums`; `Native.Shell` for `App/Native/Shell/`). Test namespaces follow the same pattern under `Native.Core.Tests`, and the visual harness uses `Native.VisualTests` with its folders. |
| Types per file | One top-level type per file, and the file name is the type name. A private nested helper that only serves its file's type is allowed. |
| Code-behind | View initialization and purely visual behavior only. Filtering, validation, saving, and state belong in view models. |
| Navigation | Typed routes: `INavigationService.Navigate(NativeRoute.X)`. Never pass route names as strings. |
| Closed values | Enums, not strings (`PlaylistVisibility`, `MusicStatusFilter`, `CollectionMetadataField`, `MetadataSaveOutcome`, `PlaybackRepeatMode`). Convert API wire strings at the boundary. |
| `async void` | Only in event handlers and `ICommand.Execute` implementations. Event handlers must capture and report their errors. |
| XAML values | Colors, margins, and sizes come from `Musify.*` tokens in `Resources/`. A new literal in a view or style needs a review note. |
| Platform boundary | Android-only types live in `Platforms/Android`; desktop-only types live in `Platforms/Desktop`. `App/Native/Native.csproj` excludes the other platform's sources. Shared XAML must not depend on a platform-only control. |

## Code rules

### Data modeling

- Make required data non-nullable. Use `null` only for meaningful absence, and document the meaning when it is not obvious.
- Do not replace `null` with empty strings, empty ids, fake objects, or arbitrary defaults.
- Model finite, application-defined sets (visibility, upload stages, states, modes) with enums, never strings or string constants. Use one enum per concept, in its own file.
- Model each operation with its own typed request. Do not use one request type with many mutually exclusive optional fields.
- Do not use tuples such as `(string Name, int Count)` for parameters, return values, fields, or collection elements. Use a `record`, or a nested record when only one type needs it, so the values have a name and a type that can evolve.

### API client and contracts

- Keep one `*Api` class per backend resource on top of `MusifyApiHttp`. Name operations after the backend operation (`ChangePlaylistAsync`, `ChangePlaylistImageAsync`).
- A `PUT` request sends every editable field. `null` on an optional field clears the stored value. Changing only a sub-resource, such as an image, uses its own `PATCH` route.
- Register every request and response type in `MusifyJsonContext`. Do not use reflection-based serialization.
- Treat user identifiers at the HTTP boundary as strings.
- When the backend contract changes, update the models, the API classes, the test server, and the tests in the same change.

### View models and state

- Put filtering, sorting, validation, form state, derived text, and save flows in view models. Code-behind handles view initialization and purely visual behavior only.
- Keep view models and services in `Native.Core` free of Avalonia types.
- Avoid `async void`: an exception thrown from it cannot be awaited or caught by the caller and can crash the process. Return `Task` or `ValueTask` instead. Use `async void` only when the signature leaves no choice, such as a framework event handler, and then catch and report every exception inside it. Asynchronous commands must capture their exceptions.
- Accept and propagate a `CancellationToken` through every asynchronous call. The token is always a required parameter: never declare `CancellationToken cancellationToken = default`, so every caller has to pass one on purpose.
- Compose child view models from their parent instead of creating them in views.

### User-visible text and styling

- Define every user-visible string in `UiText`, including messages produced by view models, and reference it from XAML with `x:Static`.
- Take colors, spacing, sizes, and radii from `Musify.*` tokens. Use literals only for one-off geometry or values derived from measured size.
- Express width-dependent layout with the viewport classes and styles, not with imperative `UpdateResponsiveLayout` methods.

### Navigation and composition

- Navigate only through the typed routes of `INavigationService`, never with route strings.
- Reach dialogs, file pickers, and the UI dispatcher through their interfaces.
- Create services and the single `HttpClient` in `AppComposition`. Views do not construct services.

### C# style

- Declare namespaces with traditional brace-delimited syntax (`namespace X { }`), never file-scoped `namespace X;`. The namespace still equals the folder path, and each file has one type named after the file.
- Compare values and `null` explicitly with `==` and `!=`, combining conditions with `&&` and `||`. Never use `is`, `is not`, `is null`, `is not null`, property patterns such as `is { } value` or `is not { } value`, or other pattern-matching shortcuts in conditions. Declare a variable and compare it explicitly instead:

  ```csharp
  // Wrong
  if (_collection?.Playlist is not { } playlist)
      return;

  // Right
  var playlist = _collection?.Playlist;
  if (playlist == null)
      return;
  ```

- Name boolean parameters descriptively and pass booleans as named arguments.
- Use `_camelCase` for private fields and `OnXClicked` for event handlers.
- Avoid target-typed `new()`. Write the type explicitly: `new List<Track>()` or `var tracks = new List<Track>();`, not `List<Track> tracks = new();`.
- Omit the `private` modifier: members of a class are private by default. Write access modifiers only when they change the visibility (`public`, `internal`, `protected`).
- Do not use tuples, named or unnamed, for parameters, return values, fields, locals, or collection elements. Use a `record` (a nested record when only one type needs it).
- Do not write comments or `/// <summary>` documentation by default. Add one only when it is strictly necessary: a decision, constraint, or workaround that the code and names cannot express. Never write comments that narrate what the next line does.
- Log what matters for diagnosing the app, with the right level: `Debug` for detail that helps while developing (request flow, state transitions), `Information` for expected significant events (sign-in, sign-out, upload completed, playback session started), `Warning` for recoverable problems (a retry, a fallback, a stale response ignored), and `Error` for failures that the user sees or that lose data, always with the exception. Use structured message templates (`"Playlist {PlaylistId} not found"`), not string interpolation. Never log tokens, passwords, authorization codes, or other secrets. New code logs through `ILogger<T>` provided by `AppComposition`; replace `System.Diagnostics.Debug.WriteLine` when you touch code that uses it.
- Leave one blank line between the members of a type: fields, events, properties, constructors, and methods, including the members of an interface. Do not stack member declarations on consecutive lines:

  ```csharp
  // Wrong
  public interface IMediaPlayback : IDisposable
  {
      event Action? Ended;
      void Pause();
      void Resume();
  }

  // Right
  public interface IMediaPlayback : IDisposable
  {
      event Action? Ended;

      void Pause();

      void Resume();
  }
  ```

- Do not use optional parameters (`= default`, `= null`, `= 0`, and so on). Every parameter is required and every caller passes it explicitly.
- Do not make a parameter nullable when a plain value already expresses "none". For example, take `double previewDurationSeconds` and pass `0` when there is no preview, rather than `double? previewDurationSeconds = null`. Use a nullable type only when `null` and every possible value mean different things.
- Never put a statement body on the same line as its header. This applies to `if`, `else`, `for`, `foreach`, `while`, `using`, `lock`, methods (including `void` methods), and lambdas with block bodies. Put the body on the next line, indented, even when it is a single statement:

  ```csharp
  // Wrong
  foreach (var item in items) collection.Add(item);
  if (track == null) return;

  // Right
  foreach (var item in items)
      collection.Add(item);
  if (track == null)
      return;
  ```

### Formatting and separation into blocks

Code must never be a dense sequence of statements without spacing. `dotnet format` normalizes whitespace but does not decide which statements belong together: whoever writes the code must write that separation. These rules apply to every model and every change, including small edits.

- Write one statement per line. Never join statements with `;` on one line.
- Inside a method, separate conceptual steps with one blank line: read inputs, validate, load data, change state, perform the external operation, and build or return the result.
- Keep the statements of one step together. Do not put a blank line between every statement, and do not put the whole method in one block.
- Leave a blank line after the closing `}` of a block (`if`, `foreach`, `using`, `try`, and so on) when another statement follows in the same scope. `else`, `catch`, `finally`, and the `while` of a `do` loop stay attached to their block.
- Leave a blank line before the final `return` when it follows a different step. A method with only one step needs none.
- Separate a guard clause (`if (...)` plus `return` or `throw`) from the code it protects.
- Use exactly one blank line between blocks. No consecutive blank lines, and no blank line right after `{` or right before `}`.
- Break long argument lists, conditions, object initializers, collection expressions, and LINQ chains across lines, one argument or clause per line, when a line passes about 120 characters or when that makes the parts easier to read.
- Order `using` directives with `System` namespaces first, then packages, then project namespaces. Do not leave unused directives.
- Before finishing, reread every touched method as a whole and check its blocks. Passing `dotnet format` does not mean the code is well organized.

```csharp
// Wrong
public async Task<PlaylistWriteResult> RenamePlaylistAsync(Guid playlistId, string title, CancellationToken cancellationToken)
{
    var trimmedTitle = title.Trim();
    if (trimmedTitle.Length == 0)
        return PlaylistWriteResult.Invalid(UiText.PlaylistTitleRequired);
    var playlist = await _api.Playlists.GetAsync(playlistId, cancellationToken);
    if (playlist == null)
        return PlaylistWriteResult.NotFound;
    playlist = playlist with { Title = trimmedTitle }; await _api.Playlists.ChangeAsync(playlist, cancellationToken);
    _store.Replace(playlist);
    return PlaylistWriteResult.Saved(playlist);
}

// Right
public async Task<PlaylistWriteResult> RenamePlaylistAsync(Guid playlistId, string title, CancellationToken cancellationToken)
{
    var trimmedTitle = title.Trim();
    if (trimmedTitle.Length == 0)
        return PlaylistWriteResult.Invalid(UiText.PlaylistTitleRequired);

    var playlist = await _api.Playlists.GetAsync(playlistId, cancellationToken);
    if (playlist == null)
        return PlaylistWriteResult.NotFound;

    playlist = playlist with { Title = trimmedTitle };
    await _api.Playlists.ChangeAsync(playlist, cancellationToken);
    _store.Replace(playlist);

    return PlaylistWriteResult.Saved(playlist);
}
```

The types in the example are illustrative, not existing APIs. The example separates input and validation, loading, the change, and the result. Do not add meaningless intermediate variables just to copy its shape.

### Platform code

- Keep Android and desktop specifics in `Platforms/Android` and `Platforms/Desktop`. Shared views and view models do not check the platform.

### Tests

- Write tests with xUnit v3. Core tests do not depend on Avalonia or the real network.
- Every new view model or service behavior comes with a test. Prefer one behavior per `[Fact]` and `[Theory]` for tables of cases.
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
- Android types belong in Android-specific sources. Keep those sources excluded from the desktop target, and keep `Program.cs` excluded from Android as configured in `App/Native/Native.csproj`.
- Shared XAML must not depend on an Android-only or desktop-only control unless the difference is isolated behind a deliberate platform-specific view or service.
- A successful desktop build does not verify the Android target. Android builds require an installed and configured Android SDK.

## Test conventions

Tests live in `Tests/Native.Core.Tests` and run on the Microsoft Testing Platform (`global.json` at the repository root selects it).

- Use xUnit v3. Use `[Fact]` for one behavior and `[Theory]` with `[InlineData]` for a table of cases. Name methods with a short English sentence describing the behavior, such as `BlankNameIsRejectedBeforeAnyRequest`.
- Tests are Avalonia-free and deterministic. Do not use `Thread.Sleep` or real delays to wait for work. Use the gates that exist instead: `TaskCompletionSource` holds (`LibraryServer.StreamGates`, `RecordingMediaPlayback.PlayGate`), `RecordingMediaPlayback.WaitForPlayCountAsync`, `QueuedDispatcher.RunPending()`, and the injected clock of `ListenTracker`. A test that depends on wall-clock time must assert only what that time cannot change.
- Use the shared doubles in `Support/` before writing new ones:
  - `LibraryServer` is an in-memory Musify API. Its collections are plain lists, every request is logged in `Requests`, and `Intercept` forces any response.
  - `ViewModelHost` wires the full view-model graph to a `LibraryServer` and `InitializeAsync()` loads the library.
  - `CoordinatorRig` and `CoordinatorHarness` build a `PlaybackCoordinator` directly, with an optional scripted remote queue (`RemoteQueueHandler` and `PlaybackSnapshotFactory`).
  - `RecordingMediaPlayback` records engine commands and reports state; `TestUploadServer` is a loopback storage target for picture and audio uploads.
  - `TestAuthentication`, `TestData`, `LibrarySeed` (library rows with a status and genres), and `TestUploads` (picker results, including zero-byte files) build the inputs.
- The phase 8A `ScenarioFixture` pattern (one ordered multi-step scenario per class, one `[Theory]` case per recorded check) remains in the older tests. New tests use plain `[Fact]`s.
- Mirror the source layout: view-model tests go in `Features/<Feature>/` (`Home` and `Profile` included), playback tests in `PlayBack/`, and existing areas keep their folder names.
- A known product gap is documented in code as `[Fact(Skip = "Known gap: ...")]` and must also appear in the progress document. Do not encode a known bug as expected behavior.
- Keep test files with CRLF line endings, brace-delimited namespaces, and one top-level type per file.

## Verification and delivery

Run these from the repository root (`Native/`).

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
- Do not edit generated files or commit secrets, signing keys, or build artifacts.
- Report which target was built, and distinguish local build verification from testing on a device or validating a real service.

## Version control

- Do not add an AI `Co-Authored-By` trailer, or any other AI attribution line, to commit messages or pull request descriptions. Commits carry only the human author.
