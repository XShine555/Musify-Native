# Native

Avalonia 12 client for Musify. Targets: desktop `net10.0` and Android `net10.0-android`.

## Scope

- Native is independent. `WebApp` is only a visual reference: no project or runtime dependency on it.
- Build only behavior and visual states backed by an existing design or an explicit request. Never invent API behavior, fake data, or unsupported actions.
- Keep shared screens platform-independent. Platform code stays in `Platforms/`.
- Root namespace: `Native`. Check the `.csproj` files before changing target frameworks or package versions.

## Structure

Solution `Native.slnx`:

- `App`: Avalonia app (views, shell, platform startup).
- `Core`: library without Avalonia (API client, auth, playback, state, view models).
- `Tests/Core.Tests`: xUnit v3 tests for Core.
- `Tests/VisualTests`: headless Avalonia harness that renders real views and writes review captures.

Dependencies point to Core. The app and the tests reference Core. Core references neither the app nor Avalonia.

- `Core` is organized by area: `Api`, `Authentication` (OIDC sign-in), `Session` (signed-in state, leases, token and secure storage), `PlayBack`, `State/Library`, `Pages/<Page>` (view models, one folder per page), `ViewModels` (shared track and collection view models, with `MusifyViewModel` as the view model of the shell only: each page gets its own view model from `PageViewModelFactory` and never the root one; `App/AppComposition` is the composition root), `Shared` (helpers), `Models`, `Services`, `Localization`.
- `App` mirrors the features with views, and adds `App/` (composition), `Shell/`, `Shared/` (components and behaviors), `Platforms/Desktop`, `Platforms/Android`, `Styles/` (one file per control family), `Resources/` (design tokens) and `Assets/`.
- Grouping inside folders: `Shared/Components` has one subfolder per kind (`Layout`, `Skeletons`, `Icons`, `Navigation`, `PlayBack`, `Tracks`, `Artwork`, `Inputs`, `Dialogs`). `Pages/Admin` (App and Core) has one subfolder per admin page, plus `Fields`/`Common` in App and `Editing`/`Lists` in Core. `Core/PlayBack` groups `Hub`, `Queues`, `Remote`, `MediaSession` and `Listening` around the coordinator, which only picks `AnonymousPlayBack` or `RemotePlayBack`; both drive the audio through `TrackPlayer` and show it in `NowPlaying`, and `Core/Api` splits `Endpoints` from `Http`. A new file goes in the matching subfolder, and its namespace gets the subfolder name.

## Code rules

Apply to new and touched code only. Generated code is never edited by hand. Do not start repository-wide rewrites unless the task asks.

### General

- Write all technical text in English: code, comments, docs, logs, errors, commit messages. Use `-`, never the em dash.
- One responsibility per method and file. No empty scaffolding, no layers that only forward calls.
- Descriptive names. Booleans read as conditions. Add units to names. Name meaningful limits, not trivial literals.
- Return early on invalid input. Do not mutate arguments unless that is the method's job.
- Handle errors at the right layer and keep the detail. Never catch only to ignore, and never return empty data for a failure.
- Do not write comments. Express intent with names and small methods.
- Never commit secrets, keys, tokens, `.env` files, or real connection strings. Never log credentials.

### Paths

- Follow the standard .NET and Microsoft conventions. No spaces in any name. Extensions are lowercase.
- .NET code, projects, and the files inside a .NET project (XAML, resources, embedded assets) use PascalCase, and a dot separates parts. A C# file is named after its top-level type, and a folder matches its namespace segment.
- Non-code files and folders outside a .NET project (documentation, scripts, configuration) use lowercase `kebab-case`.
- Names a tool or convention requires keep their form: `README.md`, `AGENTS.md`, `LICENSE`, `Dockerfile`, `appsettings.json`, `launchSettings.json`, `global.json`, `nuget.config`, `Directory.*.props`, `Native.slnx`, leading-dot names, `bin`, `obj`, and generated files.
- Rename with `git mv`. On Windows a case-only rename takes two steps.
- Existing files that do not follow this are renamed only when the task touches them, not in a repository-wide rename.

### Naming

- `PascalCase`: types, namespaces, methods, properties, events, enum members, constants, positional record parameters.
- `camelCase`: parameters and locals.
- `_camelCase`: private or internal fields.
- Enums are singular. Flags enums are plural.
- Name event handlers `OnXClicked`.
- Pass boolean arguments by name.

### Files

- Brace-delimited namespaces, never file-scoped. The namespace equals the folder path.
- One top-level type per file, named after the file. Enums, records, DTOs, and interfaces get their own files. A private helper or test double may stay with its only consumer.
- Order `using` as `System`, packages, project. Remove unused ones.

### Data modeling

- Required data is non-nullable. Nullable reference types are on, warnings are errors, and `!` is never used to silence them.
- `null` means real absence. Never use empty GUIDs, empty strings, or fake objects instead.
- One payload per operation, not one type with many optional fields. Use a small envelope plus specific payloads.
- A closed set (type, mode, state, source) is an enum, never a string. One enum per concept, one file each, `Unknown = 0` first. Validate enum values from clients, and keep wire values when replacing a string contract.
- Use a `record`, not a tuple.

### Conditions

- Do not use pattern matching to compare values or `null`. Compare with `==` and `!=`, join with `&&` and `||`, and group mixed conditions with parentheses.
- Forbidden patterns: `is null`, `is not null`, `or` and `not` combinators, property patterns, and constant and relational patterns.
- For type checks, use a type pattern that declares the variable. Use `is T` or `is not T` without a variable only when you just need the check.
- Never use `as` plus a null check for a type check.
- For a nullable struct (`T?` where `T` is a struct), check presence with `HasValue`, never with `== null` or `!= null`.

### Statements and blocks

- The body never shares a line with its header. One statement goes on the next line without braces; several use a block.
- One blank line between members of a type (interfaces too).
- One blank line between steps of a method: read input, validate, load, check, change, save, return. Keep one step's statements together. Blank line after a closing `}` when code follows, and after a guard clause.
- One statement per line. Wrap lines over about 120 characters, one argument per line.
- No target-typed `new()`. Omit `private`.
- Reread each touched method as a whole. A formatter does not decide the blocks.

### Parameters

- No optional parameters.
- No nullable parameter when a plain value means "none".
- `CancellationToken` is always required, never defaulted, and passed through every async call.

### Async

- No `.Result`, `.Wait()`, or `.GetAwaiter().GetResult()`. No unowned fire-and-forget.
- No `async void`, except where the signature forces it. Then catch and report every exception inside.
- No `ConfigureAwait(false)` by default.
- Read time through `TimeProvider`, not `DateTime.Now` or `UtcNow`.

### Dependencies and logging

- Constructor injection. No service locators or mutable static singletons.
- Log with `ILogger<T>` and named placeholders, never interpolation.
- Levels: `Debug` for development detail, `Information` for significant events, `Warning` for recoverable problems, `Error` (with the exception) for failures the user sees or data loss.
- Never log secrets. No `Console.WriteLine` or `Debug.WriteLine`.

### Tests

- Same rules as production code.
- xUnit: `[Fact]` for one behavior, `[Theory]` with `[InlineData]` for a table. Name methods as a sentence.
- Deterministic: no `Thread.Sleep`, no real network outside explicit integration tests.

## Architecture rules

- Code-behind: view initialization and purely visual behavior only. Filtering, validation, saving, and state go in view models.
- Core view models and services have no Avalonia types. Compose child view models from the parent, not in views.
- Views never own credentials, endpoints, or persistence. Create services, the `HttpClient`, and loggers in `AppComposition`.
- Classes receive `ILogger<T>` (Core references only the abstractions). `AppComposition` owns the `ILoggerFactory` and disposes it.
- Navigate with `INavigationService.Navigate(NativeRoute.X)`, never with route strings.
- Reach dialogs, file pickers, and the dispatcher through their interfaces.
- Every modal surface opens and closes through `IDialogStack`, which owns the order, the blocked background and what Back dismisses. The shell never checks for a concrete dialog or page.
- Report a failure to `IErrorReporter`: the shell shows it in the error notice, except on the pages that show their own.
- Closed values are enums. Convert API strings at the boundary.
- Do not add forwarding-only layers, duplicated models, or view models that mix unrelated features.

## API client

- One `*Api` class per backend resource over `MusifyApiHttp`. Name operations after the backend.
- `PUT` sends every editable field. `null` on an optional field clears it. A sub-resource such as an image uses its own `PATCH`.
- Register every request and response type in `MusifyJsonContext`. No reflection-based serialization.
- User ids are strings at the HTTP boundary.
- When the backend contract changes, update models, API classes, the test server, and tests in the same change.

## UI, XAML, and themes

- Every user-visible string is in `UiText`, referenced from XAML with `x:Static`.
- Colors, spacing, sizes, and radii come from `Musify.*` tokens in `Resources/`. A new literal needs a review note.
- Mirror design values from WebApp's `tokens.css` and `component-tokens.css` into the XAML resources by hand. Keep the projects buildable alone.
- Theme colors go in `ResourceDictionary.ThemeDictionaries` and are read with `DynamicResource`. Use `StaticResource` only for values that do not change with the theme.
- Keep `FluentTheme`. Use resource overrides and narrow selectors, not new control templates.
- Font: Avalonia's bundled Inter. Avalonia 12 does not support variable fonts, so do not use WebApp's variable DM Sans.
- Package fonts, images, and assets as Avalonia resources (`avares://`). Do not fetch visual assets from the network.
- `AvaloniaUseCompiledBindingsByDefault` is on. Set an accurate `x:DataType` on every view. Do not weaken bindings to silence errors.
- Lists that grow with paging are virtualized: `VirtualizingStackPanel` for rows, `VirtualizingUniformWrapPanel` for grids of equal cards.
- Menus are lists of `MenuAction` built in view models. `ActionMenu` shows them as a context menu, or as a sheet on phones.
- Icons are `IconKind` values, one per drawing in `Assets/Icons/Icons.json`.
- Reusable styles go in `Styles/`. Do not duplicate a token that already exists.
- Width-dependent layout uses viewport classes and styles, not `UpdateResponsiveLayout` methods.
- Keep keyboard navigation, visible focus, accessible names, and layouts that fit desktop and phone.
- Use Avalonia 12 APIs and the installed package versions. Check the docs before using another version's behavior.

## Platforms

- Android types live in `Platforms/Android`, desktop types in `Platforms/Desktop`. `App.csproj` excludes the other platform's sources.
- Each platform registers its services in its own `PlatformServices` (`AddPlatformServices`). Shared code never uses `#if ANDROID` or a factory per platform.
- On Android the composition belongs to the application, not to the activity: `MainView` may be created and disposed several times over one composition, so it releases every subscription in `Dispose`.
- Shared views and view models never check the platform. Shared XAML never uses a platform-only control, unless it is isolated behind a platform view or service.
- Condition target-specific package references and compile items on the target framework.
- A desktop build does not verify Android. The Android build needs a configured Android SDK.

## Native tests

- Tests are in `Tests/Core.Tests` and run on the Microsoft Testing Platform (`global.json`).
- Every new view model or service behavior gets a test. One behavior per `[Fact]`; `[Theory]` for tables.
- Tests are Avalonia-free and deterministic. Wait with gates, not real time.
- Use the doubles in `Support/` first. New tests use plain `[Fact]`s; older tests keep the `ScenarioFixture` pattern.
- The visual harness drives Avalonia from one UI thread, so only it may block on a task. Do not copy that pattern elsewhere.
- Mirror the source layout.
- A known product gap is `[Fact(Skip = "Known gap: ...")]` with the reason in the skip message. Never encode a bug as expected behavior.

## Verification

- Before finishing, run `dotnet format whitespace --verify-no-changes` and `dotnet format style --severity warn --verify-no-changes` on `Native.slnx`, build Core, the desktop app, Core.Tests and VisualTests, and run the Core tests and the headless visual harness (it fails on any `FAIL` line). The commands are in [docs/development.md](docs/development.md).
- Build the Android target too when an Android SDK is found (`AndroidSdkDirectory`, `ANDROID_SDK_ROOT`, `ANDROID_HOME`, or `../.tools/android-sdk`).
- A change is done when both targets build with 0 errors, Core tests pass (skips match known gaps), touched `.cs` files pass `dotnet format`, and, for refactors, the visual harness SHA256 matches the previous reference.
- Documentation-only changes need no rebuild. Do not commit build artifacts.
- Say which target you built, and separate a local build from a device test or a real-service check.

## Version control

- No AI `Co-Authored-By` trailer or other AI attribution in commits or pull requests.
- Commit messages in English, one logical change per commit.
- Never bypass hooks or verification (`--no-verify`).
- Touch only files that belong to the task. Leave unrelated modified files unstaged.

## Typing and async rules

- Never block a task: `.Result`, `.Wait()`, and `.GetAwaiter().GetResult()` are forbidden. A type that releases asynchronous resources implements `IAsyncDisposable`.
- Discard outdated responses with `LatestRequest`, never with a hand-made counter.
- No unowned tasks: `_ = XAsync()` is forbidden. Background work goes through the background work service, which logs its errors and is awaited on shutdown.
- Services come from the dependency injection container. No `X? x = null` locals filled in later to be cleaned up in a `catch`.
- `null` is not an operating mode: a dependency that may be missing is another type or another configuration, never a nullable parameter.
- Closed text values from the backend become enums at the JSON boundary.
- View model dependencies are named interfaces, not `Func<>` or `Action<>`.
- Pass the caller's token to every awaited call. Use `CancellationToken.None` only for cleanup that must finish after a cancellation, and prefer a token owned by the component (its lifetime) when a callback cannot receive one.
- `ConfigureAwait(false)` is only for I/O code that does not touch UI state.
- Time comes from `TimeProvider`, not `DateTime.Now` or `DateTimeOffset.UtcNow`.
- Analyzers: `VSTHRD002`, `VSTHRD100`, `VSTHRD101`, `VSTHRD110`, and `VSTHRD200` are errors. A suppression is a `#pragma warning disable` limited to the smallest scope.

## Composition root (`AppComposition`)

- Register services by constructor (`services.AddSingleton<MusifyViewModel>()`) and let the container resolve the arguments. A factory lambda that calls `GetRequiredService` for every argument is not allowed. Register an interface as a forward to its implementation only when the implementation is also registered.
- A factory lambda is only for a value the container cannot build (a platform factory, a constructor that takes a deliberate `null`). Name its parameter `provider`, never `sp`, `s`, or `p`, and let the registered type be inferred from the result instead of repeating it in angle brackets.
- Do not abbreviate names to a few letters (`sp`, `svc`, `cfg`). Use `services`, `provider`, `composition`.
- Keep helper methods that only forward arguments out of the file (no `CreateViewModel(...)` wrappers around a constructor).
- After every change to `AppComposition.cs`, run `dotnet format whitespace` and `dotnet format style --severity warn` on it before finishing.
