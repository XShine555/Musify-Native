# Project structure

Native has four projects, listed in `Native.slnx` under the `App` and `Tests` solution folders:

- `App/App.csproj`: the Avalonia app for `net10.0` (desktop) and `net10.0-android`. Views, the shell, and platform startup live here.
- `Core/`: a `net10.0` library without Avalonia. It holds the Musify API client, authentication, playback, library state, and the view models.
- `Tests/Core.Tests/`: xUnit v3 tests for `Musify.Native.Core`.
- `Tests/VisualTests/`: a headless harness that renders the real views and writes review captures. `Program.cs` holds only the entry point and mode dispatch; the checks live in `Features/`, `Shell/`, `Controls/` and `Platforms/Desktop/`, shared fixtures and helpers in `Support/`, and the packaged-icon check script in `Scripts/`.

Folder responsibilities, the refactoring rules, and the test conventions are in [AGENTS.md](../AGENTS.md). The app folders under `App/` are `App/`, `Shell/`, `Features/` (one folder per feature, holding the screens and their views), `Shared/`, `Platforms/`, `Styles/`, `Resources/`, and `Assets/`.
