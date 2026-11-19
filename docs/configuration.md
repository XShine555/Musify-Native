# Configuration

Settings come from environment variables or an embedded `Musify.Settings.json`. Environment variables win. The app never chooses a service host or client registration: an empty value is unconfigured.

```json
{
  "apiBaseUrl": "",
  "oidcIssuer": "",
  "oidcClientId": "",
  "oidcRedirectUri": "",
  "oidcScope": ""
}
```

## API

- `MUSIFY_API_BASE_URL` (or `apiBaseUrl`): the deployment's API base URL. Desktop builds set it in the launch environment, Android builds in the embedded settings.
- A missing URL disables API requests, writes a developer diagnostic and leaves the anonymous Home available.
- Use an HTTPS API and issuer on devices. The default Android network policy does not allow cleartext traffic.

## Sign-in (optional)

- `MUSIFY_OIDC_ISSUER`, `MUSIFY_OIDC_CLIENT_ID`, `MUSIFY_OIDC_REDIRECT_URI`, and optionally `MUSIFY_OIDC_SCOPE` (default `openid profile email offline_access`). Add the backend audience with `urn:zitadel:iam:org:project:id:<api-project-id>:aud`.
- Register a public native OIDC client with PKCE. Never embed the WebApp client secret or session secret.
- The redirect URI must be registered with the identity provider. Desktop uses an HTTP loopback redirect on a fixed port (`http://127.0.0.1:17453/callback`) and opens the system browser. Android uses `com.musify.app://oauth/callback`, which must match the activity intent filter and is forwarded to `AuthenticationService.HandleCallback`.
- The access token stays in memory. The refresh token is persisted in an OS-protected store: Android Keystore (AES-256-GCM), Windows DPAPI (`%LOCALAPPDATA%\Musify\session.bin`), macOS login Keychain, Linux Secret Service through libsecret. Without the library or keyring the session stays in memory and is never written unprotected. The macOS and Linux stores have only been compiled, not run.
- On launch the saved token is redeemed once: a rejected token (`invalid_grant`) is discarded, an offline failure keeps it. The stored value is bound to the issuer and client id, and sign-out deletes it.

## Local development with Docker in WSL

- Copy `App/Properties/launchSettings.example.json` to the ignored `App/Properties/launchSettings.json` and fill in the public Native client id and the API project id from the local ZITADEL registration. Run `dotnet run -f net10.0 --launch-profile Musify.Local`. No client secret is needed. Keep WSL running.
- `MUSIFY_OIDC_ALLOW_INSECURE_HTTP=true` permits the local HTTP issuer. It is off by default, does not bypass certificate validation or callback checks, and must not be used in deployed environments.
- A Windows user environment variable applies only to newly launched processes; the launch profile also works from an existing terminal. Device builds need their own reachable HTTPS configuration.

## Playback

Signed-in playback uses the server's `/playback/queue`. Native restores the queue without starting audio, requires an explicit takeover when another device owns playback, keeps command ids across uncertain retries, sends checkpoints while playing and polls for other clients' changes every five seconds. Anonymous playback is limited to the preview the server authorizes.
