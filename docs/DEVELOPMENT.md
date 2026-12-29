# Cinderella Development Guide

This guide is for maintainers and coding agents. Player-facing installation and usage instructions are in the [README](../README.md).

**Derivation & Shared Base**: **Cinderella** is derived from and adapted from **[TalosLauncher](https://github.com/carrotluo5/TalosLauncher)** (Apache License 2.0), which itself builds on architecture/patterns from [Xel Launcher](https://github.com/lTinchl/Xel-Launcher) (Apache License 2.0). Shared non-domain launcher infrastructure (RPC processor, WebView2 dual-island geometry/clip/ghost-window guard/tray flyout, website icon service, Bilibili SQLite/cache safety primitives, mirror-first self-updater, and `@launcher-kit/ui` components/styles) lives in the **[LauncherKit](https://github.com/carrotluo5/LauncherKit)** Git submodule at `shared/launcher-kit`. Game discovery, launch handshakes, account switching, and official notice templates remain Cinderella-specific for *Silver Palace* (《白银之城》) CN, Bilibili, and Global clients.

### LauncherKit Submodule Governance
- **Single write source**: `E:\Agent项目\LauncherKit` is the ONLY editable copy; `shared/launcher-kit` inside Cinderella is strictly read-only.
- **Pre-work sync check**: run `powershell -ExecutionPolicy Bypass -File .\shared\launcher-kit\scripts\check-kit-sync.ps1` before modifying Cinderella. It fails if `shared/launcher-kit` is dirty, warns about uncommitted/unpushed edits in a sibling `..\LauncherKit` checkout, and shows new `origin/main` commits (highlighting `BREAKING` commits). Sync first for normal development; urgent hotfixes may stay pinned.
- **Strict review gate**: if a task needs changes to `LauncherKit`, STOP, explain why it belongs in the base, list API/behavior changes and impact on both `TalosLauncher` and `Cinderella`, obtain explicit user approval, and edit only inside `E:\Agent项目\LauncherKit`.
- **Cross-app pre-merge verification (Option 4 Method 1)**: push a feature branch on the `LauncherKit` remote, test downstream apps against that branch/commit, then merge to `main` (no local path override hacks).
- **Dedicated sync commits**: commit submodule pointer updates separately as `chore(kit): sync LauncherKit to <version/sha>`.
- **Clean checkout**: `git clone --recursive` (or `git submodule update --init --recursive`), then `git config --local push.recurseSubmodules check`.

---

## 1. Critical Invariants & Guardrails

### 1.1 Window Geometry & WPF Island Clip Lockstep
| Layer | File | Geometry |
| --- | --- | --- |
| WPF `Window` | `src/Cinderella.Host/MainWindow.xaml` | `1304×764`, `AllowsTransparency="True"`, `WindowStyle="None"`, `Background="Transparent"` |
| `WebView2CompositionControl` | `src/Cinderella.Host/MainWindow.xaml` | `Margin="12"`, `1280×740`, `DefaultBackgroundColor="#00000000"` |
| Permanent Clip (`ApplyIslandClip()`) | `src/Cinderella.Host/MainWindow.xaml.cs` | Left Island `Rect(12, 12, 94, 716, r=16)` + Stage Island `Rect(116, 12, 1152, 716, r=16)` |
| React Root (`nativeHost`) | `frontend/src/App.tsx` | `h-screen w-screen gap-[10px] p-[12px]` |
| Left Island (`<aside>`) | `frontend/src/components/GameSidebar.tsx` | `w-[94px] rounded-[16px]` (`12 + 94 + 10 + 1152 + 12 = 1280`) |

- **Never** expand `WebView.Clip` over the transparent bezel (WebView2 Runtime 158 renders empty transparent padding black).
- **Never** put `Icon="..."` on `MainWindow.xaml` — WPF's relative pack/file lookup can throw `XamlParseException` if the output layout differs. Windows uses `<ApplicationIcon>Assets\cinderella.ico</ApplicationIcon>` automatically, and `MainWindow.xaml.cs` sets `Icon = BitmapFrame.Create(...)` defensively inside `try/catch` only when `Resources\cinderella.ico` exists.
- Keep `WebViewGhostWindowGuard` + `WebViewGhostWindowPolicy` attached to `core.BrowserProcessId`, collapse `WebView.Visibility` on minimize/tray-hide, and keep `GC.Collect()` in `App.OnExit`.

### 1.2 Modal Fade, Zero `backdrop-filter`, & `StageFrost`
- Keep `ModalHost` backdrop and `ModalShell` as siblings; sync `window.setOverlayMode` with `Boolean(modal)` to fade WPF `OuterGlassDimmer` (200 ms cubic-out, 45% black).
- **Zero** CSS `backdrop-filter` or Tailwind `backdrop-blur` in `frontend/src` (enforced by `scripts/build.ps1` and CI).
- Use `StageFrost` (`{ capture: true }` for Node 22 safety, 8-texel border clamping) for local artwork crops on `QuickToolRail`, `NoticePanel`, and popovers. Apply modal blur only to `.launcher-surface[inert][data-low-resource="false"] > .launcher-island > :is(aside, main)`.

### 1.3 Drag & Drop + Portal Rule
- Always use Pointer Events (`onPointerDown` + `window` `pointermove`/`pointerup`/`pointercancel`), never HTML5 `draggable`.
- Portal every `position: fixed` drag ghost and context menu to `document.body`, clamping coordinates inside the Main Stage Island (`x ∈ [122..1238]`, `y ∈ [20..698]` in WebView2).

### 1.4 Security, Privacy & Dynamic Handshake Safety
- **No hardcoded keys/IVs**: `SilverPalaceHandshake` scans the locally installed official launcher executable dynamically for the unique `(key, iv, env)` tuple.
- **No leaked tokens/UIDs**: `HeSdkInspector` only returns redacted metadata (`Nickname`, `ChannelName`, `GameServerId`, `SdkUidHash`, login/expire times). Never log, persist in plaintext metadata, or return over RPC any `ChannelToken`, `HeiToken`, or raw `SdkUid`. Always clear decrypted byte buffers via `CryptographicOperations.ZeroMemory` in `finally`.
- **Test isolation**: Never touch live `D:\SilverPalaceLauncherCN`, `D:\SilverPalaceLauncherGlobal`, or `%LocalAppData%\Cinderella` in unit tests; always use temp directories and `CINDERELLA_CONFIG_DIR`.

### 1.5 Build Output & Single-Instance Mutex
- Routine local test builds write to the gitignored same-named repo folder `Cinderella\` (`Cinderella\Cinderella.exe`). **Never** modify, overwrite, or kill processes running from the user's installed copy at `D:\Software\GameTools\Cinderella`. Never leave `src\Cinderella.Host\bin\` behind.
- Single-instance mutex is `Local\Cinderella.SingleInstance` (matched across `Program.cs`, `AppUpdateWorker.cs`, and `installer\Cinderella.iss`).
- Release packaging (`scripts/package-release.ps1`) requires self-contained `win-x64` output (`-p:CinderellaReleaseBuild=true`) and excludes runtime folders (`logs`, `config.json`, `playtime.json`, `WebView2`, `CustomMedia`, `CustomToolIcons`, `accounts`, `AccountSnapshots`).

---

## 2. Repository Map

```text
Cinderella.sln                         # .NET 10 x64 solution
Directory.Build.props                  # Product <Version> (X.Y.Z) & default <GitHubRepository>
LICENSE / NOTICE                       # Apache-2.0 license + TalosLauncher / Xel Launcher attribution
AGENTS.md / README.md                  # Concise guardrails & player-facing guide
.github/workflows/windows-release.yml  # CI tests, self-contained publish, Inno Setup packaging & GitHub Release
installer/
  Cinderella.iss                       # Per-user Inno Setup installer (WebView2 runtime check)
  Languages/                           # ChineseSimplified.isl + Inno-Setup-LICENSE.txt
scripts/
  build.ps1                            # Frontend tests/build -> blur check -> Release x64 build -> Core xUnit
  package-release.ps1                  # Thin wrapper delegating to shared/launcher-kit/scripts/package-windows-release.ps1 (emits -setup.exe, -update.zip, -update.zip.sha256, latest.json)
  build-icon.py                        # Generates 7-frame squircle cinderella.ico & 512×512 PNGs from 1024×1024 SR Ashley close-up (ashley-assistant-sr.png)
docs/
  DEVELOPMENT.md                       # Maintainer and agent specification (this file)
  cinderella-icon.png                  # 512×512 squircle icon preview
frontend/                              # React 19 + TypeScript + Tailwind v4 + Vite 6
  tests/                               # Node test runner (node tests/run.mjs)
  src/
    assets/                            # cinderella-avatar.png (squircle) + silverpalace-icon.png (official)
    bridge/                            # client.ts, types.ts, preview.ts
    store/useLauncherStore.ts          # Zustand store
    theme/serverThemes.ts              # CN (#84BDF7) / Global (#E8D5A3) themes
    utils/                             # toolIcons.ts, useLowResourceMode.ts
    components/                        # GameSidebar, TitleBar, HeroBackdrop, QuickToolRail, NoticePanel,
                                       # LaunchCommandBar, AppUpdatePanel, ToastStack, CinderellaAvatar (StageFrost from @launcher-kit/ui)
      modals/                          # ModalHost, AccountManagerModal, ServerSettingsModal, (ModalShell from @launcher-kit/ui)
                                       # GlobalSettingsModal, ManageToolsModal, PlaytimeModal
shared/launcher-kit/                  # Read-only LauncherKit Git submodule (Core, Host.Wpf, ui, scripts)
src/
  Cinderella.Host/                     # WPF .NET 10 host (net10.0-windows10.0.17763.0, x64)
    Program.cs                         # Update worker fast path, elevation, Local\Cinderella.SingleInstance mutex
    MainWindow.xaml(.cs)               # Transparent glass shell, DualIslandWindowHelper, LauncherKit TrayMenuWindow & WebViewGhostWindowGuard
    Bridge/                            # BridgeDispatcher.cs + Handlers/AppWindowBridgeHandler.cs
  Cinderella.Core/                     # Core library & RPC handlers (references LauncherKit.Core)
    Models/AppConfig.cs                # Config, DTOs, update DTOs
    Bridge/                            # BridgeExecutionContext.cs + Handlers/ (Servers, Accounts, MediaNotices, Tools, SettingsLogs); uses LauncherKit.Core.Bridge directly
    Services/                          # ServerCatalog (cn / bilibili / global), SilverPalaceDiscoveryService, SilverPalaceHandshake,
                                       # SilverPalaceTemplateService, HeSdkKvParser, HeSdkInspector, HeSdkAccountService, HeSdkSnapshotStore,
                                       # BilibiliAccountService (delegates SQLite & cache safety to LauncherKit.Core.Bilibili),
                                       # GameProcessService, PlaytimeService, MediaService, ToolCatalogService, WebsiteIconService (wrapper),
                                       # ConfigStore, LauncherPaths, LogHelper (via RollingLogBuffer), uses LauncherKit.Core.WebView directly,
                                       # AppUpdateService (wrapper over LauncherKit.Core.Updates; includes LauncherKit.Core.dll)
  Cinderella.Core.Tests/               # xUnit tests (discovery, handshake, HeSDK, Bilibili SDK, bridge/tools, AppUpdateService)
```

---

## 3. Virtual Hosts & JSON-RPC Bridge Surface

WebView2 virtual host mappings (`MainWindow.xaml.cs`):
- `https://app.cinderella.local/` → `wwwroot/`
- `https://media.cinderella.local/` → `%LocalAppData%\Cinderella\CustomMedia\`
- `https://toolicons.cinderella.local/` → `%LocalAppData%\Cinderella\CustomToolIcons\`
- `https://tpl-cn.cinderella.local/` / `https://tpl-bili.cinderella.local/` / `https://tpl-global.cinderella.local/` → official launcher `template/` cache

| Namespace | Methods |
| --- | --- |
| `app.*` | `app.getInfo`, `app.checkUpdate`, `app.prepareUpdate`, `app.installUpdate`, `app.openExternal`, `app.openDataFolder` |
| `window.*` | `window.drag`, `window.minimize`, `window.close`, `window.setOverlayMode`, `window.relaunchAsAdmin` |
| `servers.*` | `servers.list`, `servers.rescan`, `servers.launch`, `servers.stop`, `servers.openOfficialLauncher`, `servers.openFolder`, `servers.clearWebCache`, `servers.pickGamePath`, `servers.pickLauncherPath`, `servers.updateSettings` |
| `accounts.*` | `accounts.getState`, `accounts.add`, `accounts.importActive`, `accounts.backup`, `accounts.apply`, `accounts.prepareNewLogin`, `accounts.rename`, `accounts.setEnabled`, `accounts.setDefault`, `accounts.delete`, `accounts.reorder` |
| `notices.*` / `media.*` | `notices.getTemplate`, `media.pickCustomBackground`, `media.clearCustomBackground` |
| `tools.*` | `tools.list`, `tools.probeWebsite`, `tools.pickAndImportIcon`, `tools.add`, `tools.delete`, `tools.setVisible`, `tools.refreshIcon`, `tools.reorder`, `tools.reset` |
| `settings.*` / `logs.*` / `playtime.*` | `settings.get`, `settings.update`, `logs.get`, `logs.clear`, `logs.openFolder`, `playtime.getStats` |

---

## 4. Mirror-First Self-Update Architecture

Implemented via a thin `AppUpdateService.cs` wrapper over `LauncherKit.Core.Updates.AppUpdateService` (with `LauncherKit.Core.dll` included in `WorkerFiles` and `scripts/package-release.ps1`):

1. **Built-in acceleration mirrors** (from `LauncherKit.Core.Updates.AppUpdateMirrors.DefaultMirrors`, configurable via `UiPreferences.UseUpdateMirror`):
   - `https://edgeone.gh-proxy.org/` → `https://wget.la/` → `https://hk.gh-proxy.org/` → `https://gh-proxy.org/` → `https://ghproxy.net/` → `https://ghproxy.vip/` → GitHub direct fallback.
   - Turning `UseUpdateMirror` off reverses order to GitHub direct first, mirrors as fallback.
2. **Discovery**:
   - First fetches `https://github.com/<repo>/releases/latest/download/latest.json` across candidate endpoints (8 s per mirror, 15 s direct).
   - If `latest.json` fails everywhere, falls back to `https://api.github.com/repos/<repo>/releases/latest`.
3. **Cryptographic integrity**:
   - Downloads `.sha256` sidecar (cross-checking against `latest.json`'s `packageSha256` if present).
   - Downloads `-update.zip` across candidate endpoints to a temp file, verifies exact byte length, SHA-256 (`CryptographicOperations.FixedTimeEquals`), and every entry against `Resources/ReleaseManifest.json`. Any corrupt/HTML/truncated mirror response is discarded and retried on the next mirror or GitHub direct.
   - Redirect policy: GitHub direct strictly allowlists `github.com` and `*.githubusercontent.com`; mirrors allow HTTPS default-port redirects with integrity enforced by SHA-256 + `ReleaseManifest.json`.
4. **Atomic install & rollback**:
   - Launches copied worker executable from `.cinderella-update-<id>\worker\Cinderella.exe --cinderella-apply-update ...`.
   - Waits for parent exit via PID + mutex handshake (`Local\Cinderella.SingleInstance` / `Local\Cinderella.AppUpdate`), extracts verified files, validates `Cinderella.dll` version matches release, swaps files atomically (swapping `wwwroot` as a whole directory), rolls back on failure, restarts `Cinderella.exe`, and cleans completed stage folders on startup (`CompleteSuccessfulStartup`).

---

## 5. Build, Test & Release Procedure

- **Local build + unit tests**: `powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1`
- **Local self-contained publish check**:
  ```powershell
  dotnet publish src/Cinderella.Host/Cinderella.Host.csproj -c Release -p:Platform=x64 -p:CinderellaReleaseBuild=true -p:CinderellaOutputPath=<tmpBuild> -o <tmpPublish>
  ```
- **Headless smoke test**: set `CINDERELLA_NO_ELEVATE=1` and an isolated `CINDERELLA_CONFIG_DIR`.
- **Release**:
  1. Ensure `Directory.Build.props` `<Version>` matches the target `X.Y.Z` release and `master` CI (`windows-release.yml`) is green.
  2. Create an annotated tag `git tag -a vX.Y.Z -m "..."` and push `git push origin vX.Y.Z`.
  3. GitHub Actions builds, tests, packages via Inno Setup 6, validates the generated `-update.zip` + `latest.json`, and publishes GitHub Release with `Cinderella-X.Y.Z-win-x64-setup.exe`, `Cinderella-X.Y.Z-win-x64-update.zip`, `Cinderella-X.Y.Z-win-x64-update.zip.sha256`, and `latest.json`.
