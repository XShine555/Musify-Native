# Native application conventions

These instructions apply to the Native project. Keep the application clear, accessible, and maintainable across its Avalonia desktop and Android targets.

## Project scope

- Native is the cross-platform Musify client built with Avalonia 12 and .NET 10. Check `Native.csproj` before changing target frameworks or package versions.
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

## Responsibilities and structure

| Location | Responsibility |
| --- | --- |
| `App.axaml`, `App.axaml.cs` | Application resources, theme setup, and platform lifetime composition. |
| `Resources/` | Shared color, dimension, typography, and other design tokens. |
| `Styles/` | Reusable Avalonia selectors and application-level control styles. |
| `Components/` | Reusable presentation controls shared by pages. |
| `Pages/` | Screen-level views composed from shared components. |
| `MainView.axaml`, `MainView.axaml.cs` | Shared, platform-neutral view composition and minimal view initialization. |
| `MainWindow.axaml`, `MainWindow.axaml.cs` | Desktop window shell and window-specific behavior. |
| `Program.cs` | Desktop application startup. |
| `MainActivity.cs`, `MainApplication.cs` | Android application and activity startup. |

- Keep presentation in XAML and keep code-behind focused on view initialization and genuinely view-specific event handling. Put domain rules, API access, and substantial asynchronous workflows in appropriate view models or services.
- Create files and abstractions for a real responsibility or reuse. Avoid forwarding-only layers, duplicated models, and large view models that combine unrelated features.
- Keep dependencies flowing toward application/domain services. Views should not own credentials, endpoint configuration, or persistence details.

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
- Android types belong in Android-specific sources. Keep those sources excluded from the desktop target, and keep `Program.cs` excluded from Android as configured in `Native.csproj`.
- Shared XAML must not depend on an Android-only or desktop-only control unless the difference is isolated behind a deliberate platform-specific view or service.
- A successful desktop build does not verify the Android target. Android builds require an installed and configured Android SDK.

## Verification and delivery

- For Native code changes, build the affected target, for example `dotnet build Native.csproj -f net10.0` for desktop or `dotnet build Native.csproj -f net10.0-android` for Android. Use the existing test project if one is added and the change warrants behavioral coverage.
- For documentation-only changes, review the content and Markdown formatting; an application rebuild is not required.
- Do not edit generated files or commit secrets, signing keys, or build artifacts.
- Report which target was built and distinguish local build verification from testing on a device or validating a real service.
