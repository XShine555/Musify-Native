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

<!-- BEGIN shared:general (generated from Standards/Agents/General.md; edit it there) -->
## General rules

Base rules for every repository and every language. Language, framework, and infrastructure rules add to them. If two rules conflict, the more specific one wins, then the project's own `AGENTS.md`.

Apply the rules to new and touched code. Do not rewrite untouched files unless the task asks for it. Never edit generated files by hand.

### Language and text

- Write all technical text in English: code, comments, docs, logs, errors, scripts, commit messages.
- User-facing copy follows the product's localization. The language of the chat does not change the language of the repository.
- Keep official framework, tool, and API names unchanged.
- Use `-`, never the em dash.

### Code quality

- One responsibility per function, file, and component. Split validation, data access, transformation, state changes, and presentation.
- Create files, folders, and abstractions only for a real responsibility or real reuse. No empty scaffolding, no layer that only forwards calls.
- Use descriptive names. Booleans read as conditions. Add units when unclear.

  | Avoid | Use |
  | --- | --- |
  | `tmp`, `obj`, `res`, `cfg` | `pendingUpload`, `userProfile`, `response`, `retryOptions` |
  | `loading`, `notEnabled` | `isLoading`, `isDisabled` |
  | `timeout`, `size` | `timeoutMilliseconds`, `sizeBytes` |

- Name meaningful limits and durations (`maxRetries = 3`). Do not extract trivial literals.
- Return early on invalid input:

  ```ts
  // Wrong
  if (user) {
      if (user.isActive) {
          save(user);
      }
  }

  // Right
  if (!user || !user.isActive) {
      return;
  }

  save(user);
  ```

- Do not mutate arguments or shared data unless that is the function's job.
- Handle errors at the right layer and keep the diagnostic detail. Never swallow them:

  ```ts
  // Wrong
  try { return load(id); } catch { return []; }

  // Right: recover only when you can, otherwise let it reach the layer that can.
  ```

- Keep one style per repository. A different pattern needs a documented reason.
- Never commit secrets, keys, tokens, `.env` files, or real connection strings. Use placeholders. Never log credentials.

### Data modeling

- Required data is non-nullable. Use `null` only for real absence (no current item, lookup found nothing).
- Do not replace `null` with `""`, an empty id, a fake object, or a null-forgiving assertion (`!`).
- One payload per operation. Do not build one type with many optional fields:

  ```ts
  // Wrong
  type Command = { kind: string; trackId?: string; position?: number; volume?: number };

  // Right
  type Command =
      | { kind: 'Play'; trackId: string }
      | { kind: 'Seek'; position: number }
      | { kind: 'SetVolume'; volume: number };
  ```

- A closed set (state, mode, kind, source) is an enum or a union of literals, never a free string. Convert wire values at one boundary and validate external input.
- A partial update marks "unchanged" and "cleared" explicitly. Do not make every field nullable.
- Use a named type or record instead of a tuple. Do not use optional parameters to hide cases.

### Comments

- Comment only a decision, constraint, or workaround that the code and its names cannot show.
- Never narrate the next line. A comment does not replace a good name or a blank line.

### Logging

| Level | Use | Example |
| --- | --- | --- |
| Debug | Development detail | request flow, state change |
| Information | Expected, significant event | sign-in, upload completed |
| Warning | Recoverable problem | retry, fallback, stale response |
| Error | Failure the user sees or data loss, with the exception | save failed |

- Use templates with named placeholders, not string interpolation: `"Playlist {PlaylistId} not found"`.
- Never log tokens, passwords, or other secrets.

### Blocks and formatting

A formatter fixes whitespace. It does not decide which statements belong together. You do, in every change.

- One statement per line.
- One blank line between steps: read input, validate, load, check, change, save, return.
- Keep the statements of one step together. No blank line between every statement.
- Blank line after a closing `}` when more code follows. `else`, `catch`, `finally` stay attached.
- Blank line after a guard clause and before the final `return` (unless the function has one step).
- No double blank lines, none after `{` or before `}`.
- Long argument lists, conditions, and chains go one item per line.
- Before finishing, reread each touched function as a whole.

```ts
// Wrong
const user = await loadUser(id);
if (!user) return;
user.name = name; await save(user);
return user;

// Right
const user = await loadUser(id);

if (!user) {
    return;
}

user.name = name;
await save(user);

return user;
```

### Paths

Every folder and file name is PascalCase, with a lowercase extension. The only exception is everything inside `Src/`, `static/`, and `public/` of a web project, which follows the framework's convention.

```text
Docs/ConnectedDevelopment.md
Compose/Overlays/Production.yml
Scripts/Verify.sh
Api.Tests/PlaylistServiceTests.cs
Src/routes/user-settings/+page.svelte        (web project, inside Src/)
Src/lib/components/PlayerBar.svelte
Src/lib/stores/audio-player.svelte.ts
```

| Wrong | Right |
| --- | --- |
| `docs/connected-development.md` | `Docs/ConnectedDevelopment.md` |
| `compose_overlays/prod.yml` | `Compose/Overlays/Production.yml` |
| `my script.sh` | `MyScript.sh` |
| `Verify.SH` | `Verify.sh` |

Rules:

- No hyphens, underscores, or spaces. A dot separates PascalCase parts: `Api.Tests`, `Api.ConnectedDevelopment.Dockerfile`.
- A numeric prefix is allowed where order matters: `00-Common.conf`, `01-Default.conf` (two digits, hyphen, PascalCase).
- Tool-mandated names stay as the tool requires:
  - Leading-dot names and everything inside a leading-dot folder (`.gitea`, `.vscode`, `.env`, `.gitignore`).
  - `README.md`, `AGENTS.md`, `LICENSE`, `Dockerfile`, `compose.yml`, `package.json`, `tsconfig.json`, `appsettings.json`, `launchSettings.json`, `global.json`, `nuget.config`, `Directory.*.props`, lock files, and `<tool>.config.<ext>` (`vite.config.ts`).
  - Folders `node_modules`, `static`, `public`, `bin`, `obj`.
  - Compound extensions that tools pair by name: `Page.axaml.cs`, `Name.test.ts`, `Name.d.ts`.
- Generated files (EF Core migrations, generated API clients) keep the generator's names.
- Other justified exceptions go in `naming.allow` of the repository in `Standards/Repos.json`, with a reason.

Web projects (`naming.webSource` set in `Repos.json`), inside `Src/`, `static/`, and `public/`:

| What | Convention | Example |
| --- | --- | --- |
| Route folders | lowercase kebab-case (URL segments) | `Src/routes/user-settings` |
| Route special files | framework names | `+page.svelte`, `+layout.ts`, `+server.ts` |
| Components | PascalCase | `PlayerBar.svelte` |
| Modules, styles, assets, other folders | kebab-case | `audio-player.svelte.ts`, `theme-tokens.css`, `logo-dark.svg` |

The source root itself is named `Src/` (SvelteKit: `kit.files.src = 'Src'`); everything below it follows the table. Outside `Src/` a web project follows the general rule: `Docs/`, `Scripts/`, `Tests/`.

To add another framework, add its convention to this table and a new `webSource` value in `Scripts/CheckNames.mjs`.

Rename with `git mv`. On a case-insensitive file system a case-only rename takes two steps (`git mv a a.tmp && git mv a.tmp A`).

Check: `node <Standards>/Scripts/CheckNames.mjs --repo <Name>` (in CI add `--root <workspace>`). It lists each violation with the suggested name and exits with 1.

### Types and files

- One top-level type per file, named after the file. Records, DTOs, interfaces, and enums with their own meaning get their own file. No catch-all `Models` or `Contracts` files.
- Small types used by one consumer (props, local shapes) stay beside it.

### Asynchronous work

- Never block on async work (`.Result`, `.Wait()`, a sync wrapper).
- Every task or promise has an owner: awaited, returned, or observed with its failures handled. No fire-and-forget.
- Run independent work in parallel. Keep dependent work sequential.

### Tooling

- If a tool can check a rule (`.editorconfig`, analyzer, ESLint, Prettier), the tool enforces it. The text gives the reason and an example.
- Shared config files start with "Generated from Standards. Edit it there." Change `Standards`, then run its sync script. Do not edit them in a project.
- Line endings are LF everywhere (`.gitattributes`: `* text=auto eol=lf`, `.editorconfig`: `end_of_line = lf`).
<!-- END shared:general -->

<!-- BEGIN shared:csharp (generated from Standards/Agents/CSharp.md; edit it there) -->
## C# rules

For handwritten C# code and tests. Generated code keeps its generator's style. Apply to new and touched code only.

### Naming

Follow [Microsoft's naming conventions](https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/identifier-names), plus:

| Element | Style | Example |
| --- | --- | --- |
| Types, namespaces, methods, properties, events, enum members, constants | `PascalCase` | `TrackRepository`, `MaxRetries` |
| Parameters, locals, primary-constructor parameters | `camelCase` | `trackId` |
| Private or internal fields (not constants) | `_camelCase` | `_trackRepository` |
| Positional record parameters | `PascalCase` | `record Track(Guid Id, string Title)` |
| Flag enums plural, other enums singular | | `Permissions`, `OperationType` |

- No `_` prefix on properties, parameters, or locals. No double underscores.
- Pass boolean arguments by name:

  ```csharp
  await storage.GetUploadUrlAsync(bucket, key, preventOverwrite: true, cancellationToken);
  ```

### Namespaces and files

- Brace-delimited namespaces (`namespace X { }`), never file-scoped.
- Namespace = folder path under the project's root namespace. One top-level type per file, named after the file.
- Enums, records, DTOs, and interfaces each get their own file.
- Several types in one file only for a private helper or test double used by one consumer. Explain any other case.
- Order `using` as `System`, packages, project. Remove unused ones.

### Conditions

Pattern matching is not allowed in conditions. Compare explicitly with `==` and `!=`, and join with `&&` and `||`.

Forbidden: `is`, `is not`, `is null`, `is not null`, `is A or B`, `is not (A or B)`, `is { } x`, `is Type x`, relational and property patterns.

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

For a type check, use a cast or `as` plus a `null` comparison. Group mixed conditions with parentheses:

```csharp
if (command.Type != OperationType.Start
    && command.Type != OperationType.TakeOver
    && state.ActiveDeviceId != command.DeviceId)
    return Error.Conflict(description: "Another device owns the operation.");
```

### Closed sets as enums

- A `Type` or `Mode` property is not a string when the application controls its values. Use an enum, one per concept, one per file, with `Unknown = 0` first.
- Validate enum values from clients (undefined numbers, bad defaults).
- Changing a string contract to an enum keeps the wire values (explicit mapping), updates OpenAPI, and regenerates clients.

```csharp
ErrorOr<Success> result = command.Type switch
{
    OperationType.Start => Start(state, command),
    OperationType.TakeOver => TakeOver(state, command.DeviceId),
    _ => Error.Validation(description: "Unknown operation type.")
};
```

### Nullability

- Nullable reference types are on and warnings are errors. Never silence them with `!`.
- Required data is non-nullable. `null` means real absence (empty queue has no current entry; a lookup found nothing). Never use empty GUIDs, empty strings, or fake objects instead.
- A request with a discriminator and many optional fields allows invalid combinations. Split it: a small envelope (id, version, device) plus one payload per operation (`Start`, `Seek`, `SetPlaying`), each with only its required data.
- A compatibility adapter may read an old optional format and map it to the specific model. It must not bring back the generic nullable record.
- No tuples (`(string Name, int Count)`) in parameters, returns, fields, or locals. Use a `record`.

### Statements and members

- The body never shares a line with its header (`if`, `else`, `for`, `foreach`, `while`, `using`, `lock`, methods, lambdas with blocks). One statement goes on the next line without braces. Several statements use a block.

  ```csharp
  // Wrong
  if (track == null) return;
  foreach (var item in items) collection.Add(item);

  // Right
  if (track == null)
      return;

  foreach (var item in items)
      collection.Add(item);
  ```

- One blank line between members of a type, interfaces included:

  ```csharp
  public interface IMediaPlayback
  {
      event Action? Ended;

      void Pause();

      void Resume();
  }
  ```

- No target-typed `new()`. Write `var tracks = new List<Track>();`.
- Omit `private`. Write a modifier only when it changes visibility.

### Parameters

- No optional parameters. Every caller passes every argument.
- No nullable parameter when a plain value means "none". Use `double previewSeconds` and pass `0`.
- `CancellationToken` is always required, never `= default`.

```csharp
// Wrong
Task PlayAsync(Uri uri, double? previewSeconds = null, CancellationToken cancellationToken = default);

// Right
Task PlayAsync(Uri uri, double previewSeconds, CancellationToken cancellationToken);
```

### Async

- Pass the `CancellationToken` through every async call.
- No `async void`, except where the signature forces it (event handler, `ICommand.Execute`). Then catch and report every exception inside.
- No `.Result`, `.Wait()`, or `.GetAwaiter().GetResult()`. No unowned fire-and-forget.
- No `ConfigureAwait(false)` by default. Use it only in context-free library code.
- Read time through an injected `TimeProvider`, not `DateTime.Now` or `UtcNow`.

### Dependencies and logging

- Constructor injection (primary constructors are fine). No service locators or mutable static singletons.
- Log with `ILogger<T>` and templates, at the levels in the general rules. Replace `Debug.WriteLine` and `Console.WriteLine` in code you touch.

### Blocks

The general block rules apply. In C#, wrap lines over about 120 characters, one argument or clause per line.

```csharp
// Wrong
public async ValueTask<ErrorOr<Success>> Handle(RenameCommand command, CancellationToken cancellationToken)
{
    var item = await database.Items.FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken);
    if (item == null)
        return Error.NotFound();
    if (item.OwnerId != command.UserId)
        return Error.Forbidden();
    item.Title = command.Title; await database.SaveChangesAsync(cancellationToken);
    return Result.Success;
}

// Right
public async ValueTask<ErrorOr<Success>> Handle(RenameCommand command, CancellationToken cancellationToken)
{
    var item = await database.Items.FirstOrDefaultAsync(
        x => x.Id == command.Id,
        cancellationToken);

    if (item == null)
        return Error.NotFound();

    if (item.OwnerId != command.UserId)
        return Error.Forbidden();

    item.Title = command.Title;

    await database.SaveChangesAsync(cancellationToken);

    return Result.Success;
}
```

The example leaves out logging and error handling that real code needs.

### Tests

- Same rules as production code.
- xUnit: `[Fact]` for one behavior, `[Theory]` with `[InlineData]` for a table. Name methods as a short sentence: `RenameItem_ReturnsForbidden_WhenUserIsNotOwner`.
- Deterministic: no `Thread.Sleep`, no real network (except explicit integration tests), no assertion that wall-clock time can break.

### Review before finishing

- String discriminators that should be enums. Any pattern matching (`is`, `is not`, `is A or B`) in conditions.
- Body on the header line. Missing blank lines between members and steps.
- Optional parameters, `CancellationToken = default`. Boolean arguments without names.
- Nullable fields whose absence means "another operation does not use this". Hidden sentinels.
- Enum validation and wire compatibility.
- Casing and `_` prefix.
- Do not copy existing violations.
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

- Run `bash Scripts/Verify.sh` before finishing a change.
- The script runs, in order, and reports every failed step at the end: `sync.mjs --check` for this repository (when Standards is available next to it or in `STANDARDS_DIR`); `dotnet format whitespace` and `dotnet format style --severity warn` with `--verify-no-changes` on `Native.slnx`; builds of `Native.Core`, the desktop app (`net10.0`), `Native.Core.Tests` and `Native.VisualTests`; the Android build only when an Android SDK is found (`AndroidSdkDirectory`, `ANDROID_SDK_ROOT`, `ANDROID_HOME`, or `../.tools/android-sdk`), and skipped otherwise; `Native.Core.Tests`; and the headless visual harness, which fails on any `FAIL` line.
- After a change in `Standards`, run `node ../Standards/Scripts/Sync.mjs` (without `--check`) to update the generated files.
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

<!-- BEGIN shared:version-control (generated from Standards/Agents/VersionControl.md; edit it there) -->
## Version control

- Do not add an AI `Co-Authored-By` trailer, or any other AI attribution line, to commit messages or pull request descriptions. Commits carry only the human author.
- Write commit messages in English. Make one logical change per commit.
- Do not bypass hooks or verification (for example `--no-verify`).
- Change only files that belong to the task. Leave unrelated modified files untouched and unstaged.
<!-- END shared:version-control -->
