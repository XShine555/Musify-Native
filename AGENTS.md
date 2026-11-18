# Native application conventions

These instructions apply to the Native project. Keep the application clear, accessible, and maintainable across its Avalonia desktop and Android targets.

## Project scope

- Native is the cross-platform Musify client built with Avalonia 12 and .NET 10. Check `App/Native/Native.csproj` and `App/Native.Core/Native.Core.csproj` before changing target frameworks or package versions.
- Keep shared screens platform-independent where possible. Put platform startup and integration in the existing platform-specific files instead of spreading platform checks through views.
- Treat `WebApp` as a visual and product reference only. Native owns its XAML, resources, assets, and release configuration; do not add a project or runtime dependency on WebApp.
- Implement only product behavior and visual states supported by an existing design or an explicit user request. Do not invent API behavior, placeholder data presented as real data, or unsupported actions.
- Use the existing `Native` root namespace. The shared C# rules below describe naming, language, and comments.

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

<!-- BEGIN shared:general (generated from Standards/agents/general.md; edit it there) -->
## General rules

These rules apply to every Musify repository and to every language. Language-specific details live in the language rules. Apply them to new and touched code; do not start repository-wide rewrites of existing files unless the task asks for it. Generated files keep their generator's layout and naming, and are never edited by hand.

### Language and written text

- Write all written text in English: code, identifiers, comments, documentation (`AGENTS.md`, README files, plans, guides), error messages, log messages, diagnostics, scripts, configuration text, and commit messages. An explicitly requested exception may use another language.
- Keep official framework, tool, and API contract names unchanged.
- User-facing copy follows the product's localization requirements. It never determines the language of technical text.
- The language of the chat is not regulated by these rules. The language used in a conversation does not change the language of what is written to the repository: do not introduce Spanish or mixed-language documentation, comments, or messages.
- Use the ASCII hyphen (`-`) instead of an em dash (Unicode U+2014) in documentation, comments, developer-facing text, and user-facing copy.

### Code quality and maintainability

- Keep code clean, readable, maintainable, and consistently formatted. Prefer clear, maintainable solutions over quick workarounds, and avoid unnecessary duplication and unjustified complexity.
- Apply the Single Responsibility Principle. Separate validation, data access, transformations, state changes, transport, and presentation into readable logical blocks and focused methods, modules, or components. Avoid classes, methods, and files that take on unrelated responsibilities, and layers that only forward calls.
- Create files, directories, and abstractions only for a real responsibility or reuse. Avoid empty scaffolding, one folder per class, catch-all directories, and duplicated models or DTOs.
- Use descriptive names for variables, methods, classes, and properties. Avoid ambiguous names such as `x`, `tmp`, `aux`, `obj`, `res`, `cfg`, or `val` when a more precise meaning exists.
- Boolean names express a condition (`isLoading`, `hasSession`, `canUpload`). Avoid unnecessary negation and names that leave the meaning of `true` unclear.
- Include units in names when ambiguity is possible (`timeoutMilliseconds`, `durationSeconds`, `sizeBytes`).
- Name significant limits, durations, and domain values. Avoid scattered magic numbers and repeated configuration strings, but do not extract trivial literals into constants unless that adds meaning.
- Avoid nested conditional expressions, excessive chaining, and operators that hide side effects or branching. Introduce intermediate variables when they explain an operation's meaning.
- Prefer early returns for validation and error cases to reduce nesting.
- Do not mutate arguments or shared data unless mutation is an explicit part of the function's responsibility.
- Handle errors at the appropriate layer and keep useful diagnostic information. Do not replace failures with empty data, and do not catch exceptions only to ignore them. Expected or recoverable failures need explicit recovery.
- Keep one consistent style across the repository. Introduce a different pattern only when there is a clear technical reason, and document that reason.
- Review both file boundaries and function responsibilities before completing a change. Refactor violations in the touched feature instead of repeating them. Existing violations are not a precedent for new code.
- Never commit secrets, signing keys, `.env` files, tokens, or real connection strings. Use placeholders in samples and documentation, and never log credentials.

### Data modeling

- Make required data non-nullable by default. Do not make a field nullable or optional merely because a different operation does not use it.
- Use `null` only for meaningful absence in the domain or lifecycle, such as a missing related entity, an unsuccessful lookup, or no current queue entry. Document the meaning when it is not obvious.
- Do not replace `null` with empty strings, empty ids, fake objects, arbitrary defaults, or null-forgiving assertions. An empty collection is valid only when it represents a real empty result; it is not a substitute for required input. Use a default value only when the default is defined behavior, such as starting without shuffle.
- Model distinct operations with specific typed payloads or discriminated unions; keep only genuinely shared metadata in a common envelope. Avoid one request type with many mutually exclusive optional fields, because it hides invariants and permits invalid combinations.
- For partial changes, distinguish unchanged from explicitly cleared with a specific change or operation model, not by making every property nullable.
- Reject missing or null required input at the boundary, and update generated client contracts when a model changes.
- Model finite, application-defined sets (operation types, visibility, states, modes, sources, placements, upload stages, and other discriminators) as enums in C# or unions of string literals in TypeScript, never as free strings or collections of allowed strings. Use one enum or union per concept, and do not reuse a generic one for unrelated concepts. Reserve strings for real text, identifiers, and externally open-ended values.
- Convert external text and wire values into those closed types at one clearly defined boundary, validate input from clients and external data (including undefined numeric values and invalid defaults), and preserve existing wire and persistence contracts when introducing them.
- Give grouped values a name and a type that can evolve (a `record` in C#, a named type in TypeScript) instead of positional tuples.
- Do not use optional parameters to hide cases, and do not make a parameter nullable when a plain value already expresses "none". Cancellation is always passed explicitly.

### Comments

- Write comments only when they are strictly necessary: a decision, constraint, workaround, or non-obvious reason that the code and its names cannot express. Do not write documentation comments by default.
- Never write a comment that narrates what the next line does. Comments do not replace blank-line separation or good names.

### Logging

- Log what matters for diagnosing the application, at the right level: `Debug` for development detail (request flow, state transitions), `Information` for expected significant events (sign-in, upload completed, playback session started), `Warning` for recoverable problems (a retry, a fallback, an ignored stale response, an authorization failure), and `Error` for failures that the user sees or that lose data, always with the exception.
- Use structured message templates with named placeholders, never string interpolation. Name the entity and its id in the message.
- Never log tokens, passwords, authorization codes, or other secrets.

### Blocks and formatting

Code must never be a dense sequence of statements without spacing. Formatters normalize whitespace but do not decide which statements belong together: whoever writes the code must write that separation, in every change, including small edits.

- Write one statement per line. Never join statements with `;` on one line.
- Inside a function, separate conceptual steps with one blank line: read inputs, validate, load data, check existence and ownership, change state, perform the external operation, save or publish, and build or return the result.
- Keep the statements of one step together. Do not put a blank line between every statement, and do not put a whole function in one block. Do not add meaningless intermediate variables just to imitate an example.
- Leave a blank line after the closing `}` of a block (`if`, loops, `try`, and so on) when another statement follows in the same scope. `else`, `catch`, `finally`, and the `while` of a `do` loop stay attached to their block.
- Separate a guard clause (an early `return` or `throw`) from the code it protects, and leave a blank line before the final `return` when it follows a different step. A function with only one step needs none.
- Use exactly one blank line between blocks. No consecutive blank lines, and no blank line right after `{` or right before `}`.
- Write long argument lists, conditions, object initializers, collection literals, and call chains across several lines, one argument or clause per line, when a line passes the line width of the language or when that makes the parts easier to read.
- Before finishing, reread every touched function as a whole and check its blocks. Passing the formatter or the linter does not mean the code is well organized.

### Types and files

- Keep one top-level type per file, named after the file. Independently meaningful records, DTOs, interfaces, and enums also have their own named files. Do not collect unrelated types in generic `Contracts` or `Models` files.
- Keep small, consumer-specific data shapes and component prop types beside their consumer.

### Asynchronous work

- Never block on asynchronous work (`.Result`, `.Wait()`, `.GetAwaiter().GetResult()`, or an equivalent).
- Every task or promise has an owner: it is awaited, returned, or deliberately observed with its failures handled. No fire-and-forget work with unobserved exceptions.
- Run independent operations in parallel when useful. Keep operations sequential when they depend on earlier results, permissions, or state changes.

### Tooling

- A rule that a tool can check is enforced by that tool (`.editorconfig`, analyzers, ESLint, Prettier). The text explains why and gives the example; the tool makes it stick.
- The shared configuration files carry the header "Generated from Standards. Edit it there." Do not edit them in a project repository; change `Standards` and run its sync script.
- Line endings are LF in every repository, enforced by `.gitattributes` (`* text=auto eol=lf`) and `end_of_line = lf` in `.editorconfig`.
<!-- END shared:general -->

<!-- BEGIN shared:csharp (generated from Standards/agents/csharp.md; edit it there) -->
## C# rules

These rules apply to handwritten C# production code and tests. Generated sources keep their generator's layout, naming, and syntax. Apply them to new and touched code and to the tests of the touched feature; do not rename or reformat unrelated code as part of a focused change.

### Naming

- Follow [Microsoft's C# identifier naming conventions](https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/identifier-names), subject to the explicit rules in this file.
- Use `PascalCase` for types, namespaces, public and protected members, methods, properties, events, enum members, and constants. Flag enums use plural names; other enums use singular names.
- Use `camelCase` for parameters, local variables, and class or struct primary-constructor parameters. Positional record parameters use `PascalCase` because they define public properties.
- Prefix private or internal non-constant fields with `_` (`_camelCase`, for example `_trackRepository`). Do not prefix properties, parameters, or local variables with underscores, and do not use two consecutive underscores in handwritten identifiers. The underscore prefix is for fields, not properties.
- Name event handlers `OnXClicked`-style (`On` plus the subject and event).
- Name boolean parameters descriptively, and pass boolean values as named arguments so the call site explains the meaning of `true` or `false`:

  ```csharp
  await storage.GetUploadUrlAsync(bucket, key, contentType, expirationTime, preventOverwrite: true, cancellationToken);
  ```

### Namespaces and files

- Declare namespaces with traditional brace-delimited syntax (`namespace X { }`), never file-scoped `namespace X;`.
- The namespace equals the folder path under the project root namespace, and each file has one top-level type named after the file.
- Records, DTOs, interfaces, and enums that are independently meaningful have their own named files. Each enum is in its own named file in the appropriate layer and feature folder.
- Multiple types in one file need a strong, concrete cohesion reason. A private nested helper or implementation type, or a test double, may stay with its sole consumer only when it has no independent responsibility. Explain other exceptions in a concise comment or architecture document; small size or shared feature membership is not sufficient justification. Framework-required partial classes follow their framework layout and are not split manually.
- Order `using` directives with `System` namespaces first, then packages, then project namespaces. Do not leave unused directives.

### Comparisons and conditions

- Compare values and `null` explicitly with `==` and `!=`, combining conditions with `&&` and `||` and adding parentheses to make grouping clear. Never use `is`, `is not`, `is null`, `is not null`, property patterns such as `is { } value` or `is not { } value`, value or type patterns, or other pattern-matching shortcuts in conditions. Avoid constant, negated, relational, or property patterns as a shortcut for ordinary comparisons.
- Express any required type inspection or conversion explicitly, with casts, `as` plus an explicit `null` comparison, or type APIs. Declare a variable and compare it explicitly instead of a pattern:

  ```csharp
  // Wrong
  if (_collection?.Playlist is not { } playlist)
      return;

  // Right
  var playlist = _collection?.Playlist;
  if (playlist == null)
      return;
  ```

  ```csharp
  if (command.Type != OperationType.Start
      && command.Type != OperationType.TakeOver
      && state.ActiveDeviceId != command.DeviceId)
      return Error.Conflict(description: "Another device owns the operation.");
  ```

  ```csharp
  if (request.Context == null)
      return Error.Validation(description: "A context is required.");

  if (request.Context != null)
      Resolve(request.Context);
  ```

- `switch` over enum values may dispatch operations, using explicit enum members rather than string literals. Keep branches as readable blocks; do not compress validation and mutations into one line.

### Closed sets as enums

- A property named `Type` or `Mode` must not be a string when the application controls all its valid values. Strings and string constants still permit invalid values and give no compiler-checked dispatch.
- Keep each enum in its own named file, and give unrelated concepts their own enum.
- An enum declaration alone does not validate deserialized input: validate enum values received from clients or external data, including undefined numeric values and invalid defaults.
- When replacing a string contract with an enum, preserve the existing wire values through explicit serialization or boundary mapping, update the OpenAPI document, and regenerate client types. Do not silently change a string API into a numeric API or reinterpret persisted values.

```csharp
public enum OperationType
{
    Unknown = 0,
    Start = 1,
    TakeOver = 2
}
```

```csharp
ErrorOr<Success> result = command.Type switch
{
    OperationType.Start => Start(state, command),
    OperationType.TakeOver => TakeOver(state, command.DeviceId),
    _ => Error.Validation(description: "Unknown operation type.")
};
```

### Nullability

- Treat nullable reference types as an enforced contract (`Nullable` is enabled and nullable warnings are errors). Do not silence them with `!`.
- Required data is non-nullable; `null` means real absence (see the general data modeling rules).
- A request with a discriminator and many mutually exclusive optional properties permits invalid combinations. Split it into specific operation payloads with a small envelope containing the shared metadata.
- Example: a playback envelope contains command id, expected version, device id, and an operation. A `Next` operation requires an expected entry id; it does not contain nullable shuffle, repeat, or playlist fields. `Start` uses a specific context and an explicit selection (`Beginning`, `Track`, or `SourceItem`). Context variants require only their real data: a playlist id, a library sort, or an ordered selection. Settings contain explicit `Repeat` or `Shuffle` changes with their required values. `Checkpoint` requires a position and a playing state; `Seek` and `SetPlaying` represent those individual changes.
- Keep `null` where it expresses real absence: an empty queue has no current entry or active device, a standalone queue entry has no source-playlist occurrence, a lookup can find no row. Do not mechanically replace these cases with empty GUIDs, empty strings, zero values, fabricated objects, or null-forgiving assertions.
- Compatibility adapters may translate an older optional wire format into the specific internal model, but must not recreate the generic nullable record in application code. Preserve valid wire behavior, regenerate OpenAPI clients, and test both invalid combinations and supported compatibility paths.
- Do not use tuples such as `(string Name, int Count)`, named or unnamed, for parameters, return values, fields, locals, or collection elements. Use a `record`, or a nested record when only one type needs it, so the values have a name and a type that can evolve.

### Statement bodies, members, and syntax

- Never put a statement body on the same line as its header. This applies to `if`, `else`, `for`, `foreach`, `while`, `using`, `lock`, methods (including `void` methods), and lambdas with block bodies. Put the body on the next line, indented, even when it is a single statement.
- A single statement is written without braces, on the next line. Use a block when the body has several statements. Never collapse loops or multi-branch conditionals onto one line, and do not hide branching in nested conditional expressions.

  ```csharp
  // Wrong
  if (request.UserId == Guid.Empty) return Error.Validation(description: "A user is required.");
  foreach (var item in items) collection.Add(item);
  if (track == null) return;

  // Right
  if (request.UserId == Guid.Empty)
      return Error.Validation(description: "A user is required.");

  foreach (var item in items)
      collection.Add(item);

  if (track == null)
      return;
  ```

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

- Avoid target-typed `new()`. Write the type explicitly: `new List<Track>()` or `var tracks = new List<Track>();`, not `List<Track> tracks = new();`.
- Omit the `private` modifier: members of a class are private by default. Write access modifiers only when they change the visibility (`public`, `internal`, `protected`), and do not add redundant modifiers for style alone.

### Parameters

- Do not use optional parameters (`= default`, `= null`, `= 0`, and so on). Every parameter is required and every caller passes it explicitly.
- Do not make a parameter nullable when a plain value already expresses "none". For example, take `double previewDurationSeconds` and pass `0` when there is no preview, rather than `double? previewDurationSeconds = null`. Use a nullable type only when `null` and every possible value mean different things.
- A `CancellationToken` is always a required parameter: never declare `CancellationToken cancellationToken = default`, so every caller has to pass one on purpose.

```csharp
// Wrong
Task PlayAsync(Uri streamUri, double? previewDurationSeconds = null, CancellationToken cancellationToken = default);

// Right
Task PlayAsync(Uri streamUri, double previewDurationSeconds, CancellationToken cancellationToken);
```

### Asynchronous code

- Accept and propagate a `CancellationToken` through every asynchronous call.
- Avoid `async void`: an exception thrown from it cannot be awaited or caught by the caller and can crash the process. Return `Task` or `ValueTask` instead. Use `async void` only when the signature leaves no choice, such as a framework event handler or an `ICommand.Execute` implementation, and then catch and report every exception inside it. Asynchronous commands must capture their exceptions.
- Do not block on tasks (`.Result`, `.Wait()`, `.GetAwaiter().GetResult()`), and do not leave a task unobserved. Never start fire-and-forget work without owning its failures.
- Do not add `ConfigureAwait(false)` by default. ASP.NET Core has no synchronization context, and UI continuations must resume on the UI thread. Use it only in library code that is explicitly independent of any context.
- Read the current time through an injected `TimeProvider`, not `DateTime.Now`, `DateTime.UtcNow`, or `DateTimeOffset.UtcNow`, so tests control time.

### Dependencies and logging

- Receive dependencies through constructor injection (primary constructors are fine). Do not use service locators or static mutable singletons.
- Log through `ILogger<T>` with structured templates (`"Playlist {PlaylistId} not found"`), at the levels described in the general logging rules. Replace `System.Diagnostics.Debug.WriteLine` and `Console.WriteLine` diagnostics when you touch code that uses them.

### Separating code into blocks

`dotnet format` normalizes whitespace but does not decide which statements belong together. The general block rules apply; in C#:

- Leave a blank line after the closing `}` of a block (`if`, `foreach`, `using`, `try`, and so on) when another statement follows in the same scope.
- Break long argument lists, conditions, object initializers, collection expressions, and LINQ chains across lines, one argument or clause per line, when a line passes about 120 characters or when that makes the parts easier to read.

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

A second example, for a handler that loads, checks existence, checks ownership, applies changes, saves, and returns:

```csharp
// Wrong
public async ValueTask<ErrorOr<Success>> Handle(ChangePlayListCommand command, CancellationToken cancellationToken)
{
    var playList = await database.PlayLists.FirstOrDefaultAsync(item => item.Id == command.PlayListId, cancellationToken);
    if (playList == null)
        return Error.NotFound();
    if (playList.OwnerId != command.UserId)
        return Error.Forbidden();
    playList.Title = command.Title; playList.Description = command.Description;
    await database.SaveChangesAsync(cancellationToken);
    return Result.Success;
}

// Right
public async ValueTask<ErrorOr<Success>> Handle(ChangePlayListCommand command, CancellationToken cancellationToken)
{
    var playList = await database.PlayLists.FirstOrDefaultAsync(
        item => item.Id == command.PlayListId,
        cancellationToken);

    if (playList == null)
        return Error.NotFound();

    if (playList.OwnerId != command.UserId)
        return Error.Forbidden();

    playList.Title = command.Title;
    playList.Description = command.Description;

    await database.SaveChangesAsync(cancellationToken);

    return Result.Success;
}
```

The second example is illustrative and leaves out the logging and error handling that real code requires.

### Tests

- Tests follow the same C# rules as production code, including one type per file and brace-delimited namespaces.
- Write tests with xUnit v3: `[Fact]` for one behavior and `[Theory]` with `[InlineData]` for a table of cases. Name methods with a short English sentence that describes the behavior.
- Tests are deterministic. Do not use `Thread.Sleep` or real delays to wait for work, and do not depend on the real network unless the test is an explicit integration test.
- A test that depends on wall-clock time must assert only what that time cannot change.

### Review before completing a change

- Check whether each string discriminator represents a closed set that needs an enum, and check command dispatch, state transitions, and filters for repeated string literals.
- Check conditions for `is` or `is not`, including null checks and hidden property patterns.
- Check that no body shares a line with its header, that type members are separated by blank lines, and that boolean values use named arguments.
- Reread every touched method as a whole: each logical step is its own block, separated by one blank line, with one statement per line.
- Check for optional parameters, including `CancellationToken cancellationToken = default`.
- Check that enum validation, wire serialization, and persisted values remain compatible.
- For each nullable or optional field, identify what its absence means. If it only means "another operation does not use this", split the model instead. Check required inputs, partial-change semantics, and defaults for hidden sentinels or fabricated values.
- Check C# identifiers for the correct member casing and private field prefixes.
- Apply the rules to the touched feature and its tests; do not treat existing violations as a precedent for new code.
<!-- END shared:csharp -->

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

- Follow the shared C# test rules. Name methods with a short English sentence describing the behavior, such as `BlankNameIsRejectedBeforeAnyRequest`. Core tests do not depend on Avalonia or the real network, and every new view model or service behavior comes with a test. Prefer one behavior per `[Fact]` and `[Theory]` for tables of cases.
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

- Run `bash scripts/verify.sh` before finishing a change. CI (Gitea Actions, `.gitea/workflows/ci.yml`) runs the same script on every push to `master` and on every pull request. It checks out Standards into `_standards` using the `MUSIFY_IC_STANDARDS_TOKEN` secret (a token with read access to the Standards repository, needed because the repository is private); without the secret the sync check is skipped with a message and the rest still runs.
- The script runs, in order, and reports every failed step at the end: `sync.mjs --check` for this repository (when Standards is available next to it or in `STANDARDS_DIR`); `dotnet format whitespace` and `dotnet format style --severity warn` with `--verify-no-changes` on `Native.slnx`; builds of `Native.Core`, the desktop app (`net10.0`), `Native.Core.Tests` and `Native.VisualTests`; the Android build only when an Android SDK is found (`AndroidSdkDirectory`, `ANDROID_SDK_ROOT`, `ANDROID_HOME`, or `../.tools/android-sdk`), and skipped otherwise; `Native.Core.Tests`; and the headless visual harness, which fails on any `FAIL` line.
- After a change in `Standards`, run `node ../Standards/scripts/sync.mjs` (without `--check`) to update the generated files.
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

<!-- BEGIN shared:version-control (generated from Standards/agents/version-control.md; edit it there) -->
## Version control

- Do not add an AI `Co-Authored-By` trailer, or any other AI attribution line, to commit messages or pull request descriptions. Commits carry only the human author.
- Write commit messages in English. Make one logical change per commit.
- Do not bypass hooks or verification (for example `--no-verify`).
- Change only files that belong to the task. Leave unrelated modified files untouched and unstaged.
<!-- END shared:version-control -->
