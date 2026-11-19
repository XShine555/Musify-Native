# Configuration

API and sign-in settings, passed as environment variables or an embedded `Musify.Settings.json`.

## API

Set `MUSIFY_API_BASE_URL` to the deployment's configured API base URL. For desktop builds, this can be set in the launch environment. For Android builds, add the public API URL to the build's embedded settings file under `apiBaseUrl`.

```json
{
  "apiBaseUrl": "",
  "oidcIssuer": "",
  "oidcClientId": "",
  "oidcRedirectUri": "",
  "oidcScope": ""
}
```

The empty values are intentionally unconfigured. The application does not choose a service host or client registration. A missing API URL disables API requests and writes a developer diagnostic while leaving the anonymous Home available.

## Sign-in

Sign-in is optional. Configure the public OIDC issuer, public client ID, and redirect URI with `MUSIFY_OIDC_ISSUER`, `MUSIFY_OIDC_CLIENT_ID`, and `MUSIFY_OIDC_REDIRECT_URI`, or use the matching JSON keys above. `MUSIFY_OIDC_SCOPE` / `oidcScope` overrides the default `openid profile email offline_access` scope.

The redirect URI must be registered with the identity provider. Desktop sign-in uses an HTTP loopback redirect with a fixed port and opens the system browser. Android sign-in opens the system browser and expects the registered redirect to reopen Musify; the Android activity forwards that URI to `AuthenticationService.HandleCallback(Uri)`. OIDC uses Authorization Code with PKCE. The access token stays in memory only. The refresh token is persisted in an OS-protected store so the session survives restarts: Android encrypts it with a non-exportable AES-256-GCM key in the Android Keystore (ciphertext in app-private preferences, `allowBackup` disabled), and Windows protects it with DPAPI for the current user (`%LOCALAPPDATA%\Musify\session.bin`). macOS stores it as a generic password in the login Keychain (`WhenUnlockedThisDeviceOnly`) through Security.framework, and Linux uses the Secret Service through libsecret (`libsecret-1.so.0` plus a running keyring such as GNOME Keyring or KWallet). If the library or keyring is missing, the session stays in memory and is never written unprotected. The macOS and Linux stores have only been compiled, not run on those systems. On launch `AuthenticationService.RestoreSessionAsync` redeems the saved token once; a rejected token (`invalid_grant`) is discarded, while an offline failure keeps it for the next launch. The stored value is bound to the configured issuer and client ID, and sign-out deletes it. The account model exposes only the user ID and display name.

Register a public native OIDC client with PKCE; do not embed the WebApp client secret or session secret. Android's registered redirect must be exactly `com.musify.app://oauth/callback`, matching the activity intent filter. Use an HTTPS API and issuer on devices. The default Android network policy does not enable cleartext traffic. Include any deployment-specific API audience in `oidcScope`.

For Windows development with Docker in WSL, copy `App/Properties/launchSettings.example.json` to the ignored `App/Properties/launchSettings.json` and fill in the public Native client ID and API project ID from the local ZITADEL registration. `dotnet run -f net10.0 --launch-profile Musify.Local` loads these process environment variables; no client secret is required. The desktop callback is `http://127.0.0.1:17453/callback`. Keep WSL running while using the app.

`MUSIFY_OIDC_ALLOW_INSECURE_HTTP=true` explicitly permits the local Docker HTTP issuer. This setting is off by default; when enabled, HTTP discovery endpoints must use that issuer's authority. It does not bypass certificate validation or relax callback validation. Use HTTPS and omit this opt-in for deployed environments. To include the backend audience, append `urn:zitadel:iam:org:project:id:<api-project-id>:aud` to `MUSIFY_OIDC_SCOPE`. A Windows user environment setting applies to newly launched processes; the local launch profile also works from an existing terminal. Device builds need their own reachable HTTPS configuration and the Android callback, rather than the desktop profile.

The API client supports catalog search, user tracks and recent listening history, albums, playlists, mixes, likes, track and collection mutations, upload reservations, raw file uploads to presigned storage URLs, and ticketed track streaming. Cover image URLs use the API cover routes; the storage key fields are not public URLs. Authenticated API requests attach the current access token when one exists, while public catalog reads remain available without a session.

Signed-in playback uses the authoritative, versioned `/playback/queue` API. Native restores the queue without starting audio, requires explicit takeover when another device owns playback, preserves command IDs during uncertain network retries, and sends progress checkpoints while playing. Queue changes from other clients are polled every five seconds. Anonymous playback is limited to the individual preview authorized by the server. Listening statistics remain blank until real service data is available.
