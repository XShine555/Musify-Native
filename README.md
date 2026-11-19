# Musify Native

Musify's Avalonia 12 / .NET 10 client for desktop and Android: Home, discovery
and search, profiles, favorites, playlists, albums, uploads and editing, and a
native audio player. It talks directly to the configured Musify API and does
not depend on the WebApp server.

## Quick start

Requires the .NET 10 SDK. From the repository root:

```powershell
$env:MUSIFY_API_BASE_URL = "<the deployment's API URL>"
dotnet run --project App/App.csproj -f net10.0
dotnet test Tests/Core.Tests/Core.Tests.csproj
```

## Documentation

| Topic | File |
|---|---|
| API URL, sign-in (OIDC) and settings | [docs/configuration.md](docs/configuration.md) |
| The four projects and their folders | [docs/project-structure.md](docs/project-structure.md) |
| Build, Android, tests and the visual harness | [docs/development.md](docs/development.md) |
| Refactoring progress | [docs/refactoring-progress.md](docs/refactoring-progress.md) |
| Repository rules | [AGENTS.md](AGENTS.md) |
