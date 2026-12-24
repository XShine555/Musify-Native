# Configuration

Settings use the standard .NET configuration system with three layers: the embedded `Musify.Settings.json`, then an optional `Musify.Settings.Local.json` next to the executable (not embedded, ignored by git, same shape, for example to follow a rotating Quick Tunnel address), then environment variables with the `MUSIFY_` prefix, which win. Nested keys use a double underscore, so `Api:BaseAddress` is `MUSIFY_Api__BaseAddress`. The app never chooses a service host or client registration: an unset value is unconfigured.

Keep the local file at `App/Musify.Settings.Local.json`. A desktop build copies it next to the executable, and a publish leaves it out. Editing the copy next to the executable changes the values without rebuilding, until a build copies a newer source file. Android does not use it.

```json
{
  "Api": { "BaseAddress": null },
  "Appearance": { "Theme": "Dark", "Layout": "Platform" },
  "Auth": { "Issuer": null, "ClientId": null, "RedirectUri": null }
}
```

Each section binds to an options class (`MusifyApiOptions`, `NativeAuthOptions`) with a `SectionName` and an `IValidateOptions<T>` validator, the same shape as the backend. The values are validated once when the app starts, and consumers inject the options class and not `IOptions<T>`. Validators are written by hand and binding uses the configuration source generator, because the desktop build is published with Native AOT.

## API

- `Api:BaseAddress` (`MUSIFY_Api__BaseAddress`): the deployment's API base URL, an absolute HTTP(S) URL without user info. Desktop builds set it in the launch environment, Android builds in the embedded settings.
- Behind the Cloudflare Quick Tunnel the API is served under `/musify-api/` on the same origin as the issuer, so the value is `https://<tunnel host>/musify-api`.
- A missing or invalid value shows the setup screen with the reason. Nothing else starts until it is fixed.
- Use an HTTPS API and issuer on devices. The Android network policy does not allow cleartext traffic. Debug builds make an exception for the local development hosts in `App/Platforms/Android/NetworkSecurity/LocalDevelopment.xml`; a Release build for a phone on the same network needs `-p:AllowLocalCleartext=true`.

## Appearance

- `Appearance:Theme` (`MUSIFY_Appearance__Theme`): `Dark` (default) or `Light`. It is the counterpart of the WebApp `?theme=light` parameter; the app has no in-app switch, like the web.
- `Appearance:Layout` (`MUSIFY_Appearance__Layout`): `Platform` (default) keeps the desktop layout and its minimum window size on a computer, and the compact layout on Android. `Responsive` follows the window size on any device, to check the phone layout on a computer. Debug and Release behave the same.
- Any other value shows the setup screen with the reason.

## Sign-in (optional)

- The `Auth` section is optional. With no value in it the app runs anonymously and sign-in is unavailable. Once any value is set, `Auth:Issuer`, `Auth:ClientId` and `Auth:RedirectUri` are all required, and a mistake shows the setup screen with the reason.
- `MUSIFY_Auth__Issuer`, `MUSIFY_Auth__ClientId`, `MUSIFY_Auth__RedirectUri`, and optionally `MUSIFY_Auth__Scope` (default `openid profile email offline_access`). Add the backend audience with `urn:zitadel:iam:org:project:id:<api-project-id>:aud`.
- Register a public native OIDC client with PKCE. Never embed the WebApp client secret or session secret.
- The redirect URI must be registered with the identity provider. Desktop uses an HTTP loopback redirect on a fixed port (`http://127.0.0.1:17453/callback`) and opens the system browser. Android uses `com.musify.app://oauth/callback`, which must match the activity intent filter and is forwarded to `AndroidAuthenticationRedirectFlow.HandleCallback`.
- The access token stays in memory. The refresh token is persisted in an OS-protected store: Android Keystore (AES-256-GCM), Windows DPAPI (`%LOCALAPPDATA%\Musify\session.bin`), macOS login Keychain, Linux Secret Service through libsecret. Without the library or keyring the session stays in memory and is never written unprotected. The macOS and Linux stores have only been compiled, not run.
- On launch the saved token is redeemed once: a rejected token (`invalid_grant`) is discarded, an offline failure keeps it. The stored value is bound to the issuer and client id, and sign-out deletes it.

## Local development with Docker in WSL

- Copy `App/Properties/launchSettings.example.json` to the ignored `App/Properties/launchSettings.json` and fill in the public Native client id and the API project id from the local ZITADEL registration. Run `dotnet run -f net10.0 --launch-profile Run`. No client secret is needed. Keep WSL running.
- `MUSIFY_Auth__AllowInsecureHttp=true` permits the local HTTP issuer. It is off by default, does not bypass certificate validation or callback checks, and must not be used in deployed environments.
- The Deploy repository starts the backend stack for this: `musify up` (this computer) or `musify up lan` (a phone on the same network, with the API at `http://<LAN address>:5111` and the issuer at `http://<LAN address>:8080`). See its `docs/quick-start.md`.
- A Windows user environment variable applies only to newly launched processes; the launch profile also works from an existing terminal. Device builds need their own reachable HTTPS configuration.

## Logs

Besides the debugger output, every build writes Information and higher to `logs/musify.log` in the app data folder (`%LOCALAPPDATA%\Musify` on Windows). The file is limited to 1 MB and the previous one is kept as `musify.log.1`. `LogRedactor` removes query strings and bearer tokens.

## Playback

Signed-in playback uses the server's `/playback/queue`. Native restores the queue without starting audio, requires an explicit takeover when another online device owns playback, claims the session when its owner is known to be offline, keeps command ids across uncertain retries, sends checkpoints while playing and learns about other clients' changes through the playback hub (`/playback/hub`, the official SignalR client, Native AOT compatible). The hub connection reconnects without limit, sends the access token of the signed-in user on every connect, registers the device, sends a heartbeat every 15 seconds and unregisters the device on shutdown. The queue is polled every 30 seconds as a fallback while the hub is connected and every five seconds while it is not. Failures are logged as warnings (never with tokens) and retried. Anonymous playback is limited to the preview the server authorizes.
