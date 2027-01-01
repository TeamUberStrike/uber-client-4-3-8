# UberStrike Client 4.3.8

## License
  This project is licensed under the GNU General Public License v3.0 (GPL-3.0). See the LICENSE file for details.

## Setup
- Install Unity Hub -> https://unity.com/download
- Add the repository in Unity Hub
- Unity Hub will automatically select the required Unity version

- Inside the Unity Editor Latest.unity is used. Outside the Editor, running the application Spaceship.unity is the entry point.

### Local Photon Server
  You can choose to use local Photon Game/Comm servers instead of configuring this in the database.
  Turn isEnabled on:
```
./UberStrike.Unity/Assets/Scenes/Latest.unity:8127:  _localGameServer:
./UberStrike.Unity/Assets/Scenes/Latest.unity:8131:  _localCommServer:
```

## Unity MCP (AI editor integration)

The Unity project pins [MCP for Unity](https://github.com/CoplayDev/unity-mcp) (`com.coplaydev.unity-mcp`, v10.3.0) in `UberStrike.Unity/Packages/manifest.json`; Unity installs it automatically.

Prerequisites: `uv` (the MCP server runs on Python 3.10+):

```
curl -LsSf https://astral.sh/uv/install.sh | sh
```

1. In the Unity Editor: **Window → MCP for Unity**.
2. Set the port to **8090** (8080 is used by Adminer on this machine) and click **Start Server**.
3. Add the server to `~/.config/opencode/opencode.json`:

```json
"mcp": {
  "unity": {
    "type": "remote",
    "url": "http://127.0.0.1:8090/mcp",
    "enabled": true
  }
}
```

4. Restart opencode and run `/mcp` to confirm `unity` is connected.

Notes:
- Use `127.0.0.1`, not `localhost` (the server binds IPv4; `localhost` may resolve to `::1`).
- The connection drops after script recompiles or leaving Play mode — reconnect via `/mcp` or the MCP for Unity window.
- If HTTP transport is unavailable, use stdio instead (use `~/.local/bin/uvx` if opencode cannot find `uvx`):

```json
"unity": {
  "type": "local",
  "command": ["uvx", "--from", "mcpforunityserver", "mcp-for-unity", "--transport", "stdio"],
  "enabled": true
}
```

## Build Versioning

GitVersion is required for local builds:

- macOS: `brew install gitversion`
- Windows/Linux: download `gitversion-win-x64-*.zip` / `gitversion-linux-x64-*.tar.gz` from [GitVersion releases](https://github.com/GitTools/GitVersion/releases) and add it to `PATH`

`GitVersion.yml` is in the v7 format — GitVersion 7.x (or later) is required; older 5.x/6.x releases will reject it.

**Release:** write `+semver: minor` (or `patch`, `major`) into the title of the pull request, in a stack into the top one. Only the title gets to `main`, so a commit message in the branch has no effect. After the merge GitHub creates the git tag for this commit, like `v4.4.0`, and builds the Easy Anti-Cheat package for production (`.github/workflows/unity-builds.yml`), for now no other platform. A tag that you push yourself is built the same way. The first one has to come from you, before it GitVersion finds no new version: `git fetch && git tag v4.3.8 origin/main && git push origin v4.3.8`. All other builds use the dev servers. The web service only lets versions in that are in its database, so add the new one there first, with its maps. Builds after the tag `v4.3.8` keep its version (`4.3.8-main.1`) and need no new entry.

A tag makes `UberStrikeSetup-<tag>`, the download for players, and `UberStrike-Windows-EAC-<version>`, the signed files in it. To sign them, GitHub needs our key as two secrets in the environment `Unity`:

```
base64 -w0 base_private.key | gh secret set EAC_PRIVATE_KEY --env Unity
base64 -w0 base_public.cer | gh secret set EAC_PUBLIC_CERT --env Unity
```

## iOS Build Notes

These settings/fixes are required for the iOS (iPhone/iPad) IL2CPP build to work. They are already committed — this section documents why they exist, in case a Unity upgrade or re-export regresses them.

### Signing & build target (ProjectSettings.asset)
- `appleEnableAutomaticSigning: 1` — exports the Xcode project with `CODE_SIGN_STYLE = Automatic`. With this off, Unity exported a manual-signing project with empty provisioning references and device builds failed to sign.
- `appleDeveloperTeamID: S4CNK69FK9` — the Xaver Gruber team that owns provisioning profiles for `eu.yoxa.uberstrike`. If you use another Apple account/team, change this in Unity: Player Settings → iOS → Signing → Team ID.
- `targetDevice: 2` — iPhone + iPad (`1` is iPad-only; the export then generates `TARGETED_DEVICE_FAMILY = 2`).

### IL2CPP managed-stripping preservation (Assets/link.xml)
`managedStrippingLevel` is 1 (Low) for all platforms. Without `link.xml`:
- `SecureMemory<T>` fails at login: `ExtendableEnum` const tables (`CmuneDataType`, `UberStrikeDataType`) are only read via reflection, so the linker strips them → `"Decode Object failed because found unrecognized datatype 6"` / `"CmuneSecureVariable failed decrypting Data"`.
- `Singleton<T>` constructs instances via reflection on private constructors.
- Prime31 StoreKit callbacks arrive via `UnitySendMessage` (string dispatch).

`link.xml` therefore preserves `Assembly-CSharp`, `UberStrike.UnitySdk`, `P31RestKit` and `System.Linq.Enumerable`. (No Photon AOT hints needed — Photon3Unity3D was removed and the rebuilt SDK has no `MakeGenericType` deserialization.)

### Plain-HTTP content downloads
The content CDN (`ContentBaseUrl = http://client-dev.uberstrike.com/` for maps/images/audio) is plain HTTP only; the host's 443 listener presents a certificate that does not match the domain, so upgrading the URLs to `https://` is not an option until a real cert is installed. Therefore:
- `insecureHttpOption: 2` (AlwaysAllowed) in ProjectSettings.asset — release builds otherwise throw `InvalidOperationException: Insecure connection not allowed`.
- `Assets/Editor/IosBuildPostProcessor.cs` re-applies the `NSAppTransportSecurity`/`NSAllowsArbitraryLoads` exception to Info.plist after every export (Unity regenerates Info.plist each build).
- `TextureLoader` catches synchronous `WWW`/`UnityWebRequest` construction exceptions and falls back to the placeholder texture instead of an unhandled OnGUI exception.

### Maps are baked into the build on mobile
All `Level*` scenes are in Build Settings, and on mobile `LevelManager.MapLoader` loads them directly via `Application.LoadLevelAdditiveAsync(SceneName)` — it must not fall through to the desktop CDN asset-bundle path (`WWW.LoadFromCacheOrDownload`), which hangs forever ("StartLoadingMap ... timeout: True" → infinite loading bar when joining training or any game).

- Mobile channels request `MapType.HighDefinition` map data (`AuthenticationManager`); the server's 4.3.8 map rows are all `MapType=2` (HD).
- The embedded mobile config (`ApplicationDataManager.mobileConfigXml`) must keep `ChannelType="IPad"` on iOS — `IsMobile` gates the baked-scene path and the mobile UI. The dev server whitelists the iOS channel for 4.3.8.

### Dev config
`EditorConfiguration.xml` (editor) / `mobileConfigXml` (mobile builds):
- `WebServiceBaseUrl = https://ws-dev.uberstrike.com/`
- `ContentBaseUrl = http://client-dev.uberstrike.com/`

### Build & deploy script (`build-ios.sh`)
One-command device deployment:

```
./build-ios.sh
```

1. Exports the iOS player from Unity in batchmode via the existing `SceneExporter.BuildiOS` (also available as **File → Build UberStrike → Internal Dev → iOS**; builds the Editor Build Settings scene list) into `UberStrike.Unity/BuildIos`.
2. Compiles with `xcodebuild` (scheme `Unity-iPhone`, automatic signing, `-allowProvisioningUpdates`).
3. Installs the `.app` and launches `eu.yoxa.uberstrike` on the connected device via `devicectl`.

Overridable via env vars: `UNITY`, `DEVICE` (auto-detects the first connected iPhone/iPad when unset), `BUNDLE_ID`, `DEVELOPMENT_TEAM` (default `S4CNK69FK9`), `CONFIGURATION`, `SCHEME`, `BUILD_METHOD`. The Unity Editor must be closed (batchmode needs the project lock), and Xcode must have the signing account/team set up once.

## Easy Anti-Cheat (64-bit Windows)

Easy Anti-Cheat (EAC) comes with Epic Online Services (EOS). It only exists in the 64-bit Windows player. All other
builds (32-bit Windows, WebGL, Android, iOS, editor) compile without it.

- `References/EOS` (submodule): the public Unity plugin that PlayEveryWare makes with Epic, version 6.1.2. In it are Epic's EOS SDK 1.19.1.2, the EAC launcher and the signing tool. Only the 64-bit Windows build needs it, run this once (with [Git LFS](https://git-lfs.com)): `git submodule update --init --depth 1`. The build copies the needed parts to `Assets/Plugins/EOS` (git-ignored). The SDK has no 32-bit DLL.
- `Assets/Scripts/Network/Nakama/EasyAntiCheat.cs`: starts EOS, signs in to EOS with the UberStrike account (server RPC `uber_eac_token`, no Epic account needed) and runs the EAC session of the current game room.
- `tools/UberStrikeWatch`: small program that starts with the protected game. EAC closes the game with exit code `0xEEACxxxx` when it finds a cheat tool like Cheat Engine, without telling the game. The program sees the code and reports it to the server, now or at the next start, always for the player who was logged in.
- Match op 90 carries the data: the server says hello `[0]`, the client answers `[0][id token]`, then both send `[1][EAC data]`; `[3][text]` from the client = cheat or damaged file found (see "When EAC finds a cheat"). Builds without EAC answer `[2][platform]`. The server part is `nakama/server/go/internal/anticheat` in photon-migration.
- Two kinds of games when the server runs with `UBER_EAC_MODE=kick`:
  - **Protected** (bit `GameLoader.RoomProtected`): only players that EAC has confirmed. A game created by a protected Windows client is protected. The list labels them "Anti-Cheat protected - Windows only". Builds without EAC show them locked, and the server removes them there whatever platform they claim.
  - **Open** (bit `GameLoader.RoomNoAntiCheat`): only web and mobile, labeled "No Anti-Cheat - Mobile only". A Windows client with EAC shows them locked and does not join them (`GameLoader.CanJoin`, also for a join from the chat), and the server removes a player with EAC from one. Windows without EAC can join neither kind: the list shows both locked, and the server removes it.
  - Admins see and join both kinds on every platform, also without EAC. The server decides this by the access level of the login.
  - The server sets the bits. If it does not run with `kick`, it sets neither: its games are for everybody.
- The game's own checks (`CheatDetection.cs`: changed weapon or movement values, ammo, points or level) do not run in the WebGL and iOS builds.

Build and package:

1. `UberStrike.Unity/Assets/StreamingAssets/eos-config.json` names our product at Epic and the login of the game (`productId`, `sandboxId`, `deploymentId`, `clientId`, `clientSecret`). It is in every build and players can read it, so it only ever holds a client with the GameClient policy, never a server client. Only the 64-bit Windows game uses it.
2. Unity: **File → Build UberStrike → Local / Internal Dev / External QA / Production → Windows Standalone 64bit (EAC)**. Output: `UberStrike.Unity/Latest/Windows64Standalone`. The normal Windows builds (32-bit, without EAC) are the other entries of these menus. The production build stops while `StreamingAssets/nakama.json` has `devAuth: true`: set it to `{"tlsHost":"realtime.uberstrike.com"}` first, the players then log in with the signed token of the web service.
3. Sign it (Python 3). `~/keys/uberstrike-eac` is the folder with `base_private.key` and `base_public.cer` from Epic's portal, `--out` a new folder:

   ```
   ./package-eac.py --keys ~/keys/uberstrike-eac --out ~/UberStrike-EAC
   ```

   This adds the launcher, signs, verifies and makes `~/UberStrike-EAC.zip`. Any file changed after signing breaks the package. `--realtime` and `--webservice` set tunnel addresses for a dev package, `--login-token` (with `--realtime`) the signed login.

The production build does step 3 by itself and fails without the two files in `~/keys/uberstrike-eac`. On Windows it also makes the download for players, `UberStrike.Unity/Latest/UberStrikeSetup.exe`, with Inno Setup 6. Install that once: `winget install JRSoftware.InnoSetup --scope machine`.

GitHub only makes the Easy Anti-Cheat build for a git tag, signed (see "Build Versioning").

On the player's PC: run `UberStrikeSetup.exe` (`Installers/Windows/UberStrikeInstaller.iss`). It copies the game, installs Easy Anti-Cheat [the way Epic describes](https://dev.epicgames.com/docs/epic-online-services/trust-and-safety/anti-cheat-interfaces/anti-cheat-interfaces#windows-service-installer) and makes shortcuts to `start_protected_game.exe`. Uninstalling removes all of it. With only the zip, first run `EasyAntiCheat\EasyAntiCheat_EOS_Setup.exe install <productId>` once as administrator, or the launcher says "Easy Anti-Cheat is not installed". The log (`Player.log`) shows `[eac] client is protected` and, in a game room, `[eac] signed in to EOS` and `[eac] session started`. Starting `UberStrike.exe` directly gives `[eac] not protected` and restarts the game once through the launcher.
The 64-bit Windows build only runs with EAC. Started directly, `UberStrike.exe` starts itself again through the launcher. If it still runs without EAC (the launcher is missing or did not start, EOS did not start, or it was started with `-eacrestarted`), it shows "Easy Anti-Cheat is not running" before the login and closes: the server would let it into no game. To try a build without the signing key, delete `eos-config.json` from its `StreamingAssets`: it then runs without EAC, and a server that requires EAC removes it from every game.

Never commit or ship the integrity key `base_private.key`.

### Settings of the server

Easy Anti-Cheat is switched on in the game server, in `nakama/server/.env` of photon-migration, for production in `nakama/deploy/.env`:

| Variable | Value |
|---|---|
| `UBER_EAC_MODE` | `off` (default): nothing happens. `log`: only saves what it finds. `kick`: removes and bans |
| `UBER_EAC_BAN_MINUTES` | length of the ban after a found cheat, default `360`. `0` = only kick |
| `UBER_EOS_PRODUCT_ID` | same value as `productId` in `eos-config.json` |
| `UBER_EOS_SANDBOX_ID` | same value as `sandboxId` in `eos-config.json` |
| `UBER_EOS_DEPLOYMENT_ID` | same value as `deploymentId` in `eos-config.json` |
| `UBER_EOS_CLIENT_ID` | a client only for the server, with Epic's policy TrustedServer. Never the `clientId` of `eos-config.json` |
| `UBER_EOS_CLIENT_SECRET` | the secret of that client. Only in this `.env`, never in git or in the game |

Then `docker compose up -d --build` (production: `nakama/deploy/DEPLOY.md`). If one of the five `UBER_EOS_` values is missing, EAC does not start; with `kick` the server does not start either. The log says which one.

### When EAC finds a cheat

The server decides what happens. With `UBER_EAC_MODE=kick`:

| Found | The player is | Banned |
|---|---|---|
| EAC tells the game that it found a cheat tool, foreign code or changed memory | removed from the game at once | 6 hours |
| EAC closes the game because of a cheat tool | out, because the game is closed. `UberStrikeWatch` reports it to the server | 6 hours |
| The game itself finds changed weapon or movement values, ammo, points or level | removed at once | 6 hours |
| Epic's server asks our server to remove the player | removed | no: it does not say why, and the same message comes for a damaged game file |
| A game file is changed, damaged or missing | removed, and reads which file it is | no |
| Windows without EAC | removed | no |

The ban ends by itself, after the time in `UBER_EAC_BAN_MINUTES`. Every case with the text the player reads: `nakama/CONFIG.md` in photon-migration.

## WebPlayer (WebGL) publish

1. Build in Unity: **File → Build UberStrike → Production → Web Player (Main Only)** → output in `UberStrike.Unity/Latest/WebPlayer/` (`index.html`, `Build/`, `TemplateData/`, `StreamingAssets/`, `UberStrike.xml`).
2. `./deploy_webplayer.py` SFTPs the folder to All-Inkl (credentials in gitignored `.env`):
   - `REMOTE_WEBPLAYER_PATH=/www/htdocs/w01a5092/UberStrikeWebgl438` (All-Inkl web root of the domain)
   - skips `Map-*.unity3d` (maps come from the CDN via `deploy_maps.py` → `REMOTE_MAPS_PATH`)
   - also deploys `content-server.htaccess` as `.htaccess` (CORS headers)
3. Maps: `./deploy_maps.py` stages `Map-XX-*.unity3d` → `LevelName.unity3d` and uploads them to the maps path.

### Local dev tunnels (mobile testing)

`./dev-tunnel.sh` exposes the local WebGL build and the local webservice
over Cloudflare quick tunnels so an iPhone can test them (HTTPS via the
Cloudflare edge, no insecure-connection warnings):

- **Webplayer tunnel** — docker container `cloudflared-webplayer`,
  Cloudflare quick tunnel `--url http://localhost:8000` → forwards to
  `webplayer_serve.py`.
- **Webservice tunnel** — docker container `cloudflared-ws`,
  Cloudflare quick tunnel `--url http://localhost:9000` → forwards to the
  webservice in the Windows VM (WcfSvcHost or IIS; docker port map `9000:9000`).

Both quick-tunnel URLs are random and change on every restart. The script
just starts the requested tunnel and prints its URL; it does NOT rewrite
the build config. The webservice URL is hardcoded in `SceneExporter.cs`
(`GetWebserviceBaseUrl` → `WebserviceLocation.Localhost`, used by the
Internal Dev WebGL build menu) — update that constant and the generated
`UberStrike.xml` when the tunnel URL changes. Because the page is HTTPS,
the webservice must also be HTTPS — hence the second tunnel (plain
`http://192.168.1.51:9000/` from an HTTPS page is blocked as mixed
content, and `localhost:9000` on the phone is the phone itself).

Stop the tunnels with `docker rm -f cloudflared-webplayer cloudflared-ws`;
logs via `docker logs -f <container>`.

### Domain + HTTPS (uberstrike.app)

- Cloudflare DNS: `uberstrike.app` → CNAME `w01a5092.kasserver.com`, **Proxied** (orange cloud).
- Cloudflare SSL/TLS mode: **Flexible**. All-Inkl has `SSL-Schutz` deaktiviert and redirects HTTPS → HTTP on the origin, so Full mode 301-loops; Flexible terminates TLS at Cloudflare and talks plain HTTP to All-Inkl.
- All-Inkl domain config: root directory `/www/htdocs/w01a5092/UberStrikeWebgl438/`.
- `UberStrike.xml` `ContentBaseUrl` must be HTTPS or same-origin, otherwise the browser blocks map/image/audio downloads as mixed content from the HTTPS page.
