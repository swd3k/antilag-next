# Changelog

All notable changes to **AntiLag Next** are documented in this file.

Format based on [Keep a Changelog](https://keepachangelog.com/).  
Versioning follows [Semantic Versioning](https://semver.org/).

### How this file is maintained

This changelog is the **full product history** — not a marketing blurb. Anyone should see **what shipped and why** without reading git log.

| Rule | Detail |
|------|--------|
| **Write as you go** | Every user-visible or security-relevant change lands under `[Unreleased]` in the **same commit** (or PR) as the code. |
| **Be concrete** | Prefer “what broke / what the user sees / what we did” over ticket IDs or vague “improvements”. |
| **Sections** | Use `Added` / `Fixed` / `Changed` / `Security` / `Docs` / `Notes` as needed. Empty sections may be omitted for a version; `[Unreleased]` keeps placeholders. |
| **Ship ritual** | On release: move `[Unreleased]` → `## [x.y.z] — YYYY-MM-DD`, bump `Directory.Build.props` + installer, update version map + README download links. |
| **Language** | Changelog body is **English** (stable for GitHub Releases). UI copy lives in `wwwroot/i18n`. |

---

## [Unreleased]

Work in progress after the last tagged/versioned section. Move bullets here first; clear this block when cutting a release.

### Added
- *(none yet)*

### Fixed
- Apply-session backups are now atomically persisted before each registry, power-plan, or service mutation; crash recovery can restore snapshots even if the process terminates before the final commit.
- Failed snapshots now stop the corresponding system mutation, and the incomplete-apply marker is retained until a full rollback succeeds.

### Changed
- *(none yet)*

### Security
- *(none yet)*

### Docs
- `docs/ARCHITECTURE.md`: join the Scope honesty and Roadmap tables (blank lines had split them in GitHub).
- Docs pass for 1.4.1: architecture (plugins, safety, Photino hot path), plugin guide (`*.plugin.dll`, System32), QA smoke (timer / AC / SHA256 / session restore), IMPROVEMENTS recipes.

---

## [1.4.1] — 2026-08-22

**Theme: security patch + chip logo in the app.**

### Security
- Silent Setup update now **requires a matching SHA256** from the same release’s `SHA256SUMS.txt` before the installer is launched. Downloads land in `%ProgramData%\AntiLagNext\update`, not `%TEMP%`.
- `powercfg.exe`, `schtasks.exe`, `ipconfig.exe`, and `shutdown.exe` are resolved under **System32** (PATH hijack under elevation).
- Autostart task path rejects extra shell metacharacters (`& | < > ^ %`).
- Plugin toggles no longer interpolate ids into inline `onchange` HTML.
- Crash recovery restores **only the apply-session backup**, not “newest JSON in AppData” (planted `NameServer` / `ImagePath` no longer auto-applies).
- Backup restore **refuses persistence values** (`ImagePath`, `NameServer`, `AppInit_DLLs`, `Debugger`, …) even under allowlisted key prefixes.
- Updater ignores prerelease tags (`1.5.0-rc` is not treated as 1.5.0). PE probe fails closed.

### Fixed
- Sidebar version placeholder was stuck on **1.3.1** until `getState` (flash).
- Updater `User-Agent` still said 1.3.1.
- Window / tray / installer icon now use the cyan CPU/power mark (1.4.0 Setup still shipped the old lightning bolt).

### Changed
- Product version **1.4.1**.
- Working-set trim also skips `LsaIso` / `Secure System` / `NisSrv`.

### Docs
- README hero banner replaced with the authored 1146×644 mock (chip logo, before/after scheduling-latency charts).

---

## [1.4.0] — 2026-08-22

**Theme: Win11 timer actually works + stop harming laptops.**

### Added
- **Global timer on Windows 11 22H2+:** catalog tweak `GlobalTimerResolutionRequests=1` (reboot) so games inherit the hold. UI shows timer scope: global / this-process-only / reboot needed.
- **`timeBeginPeriod`** (winmm) paired with `NtSetTimerResolution` — documented API Windows 11 actually honors.
- Health audit for the global-timer DWORD (Fix recommended can apply it).
- **SHA256SUMS.txt** attached to GitHub Releases.
- Settings schema **v3**: built-in Gaming / Max presets turn off HAGS and working-set trim once (custom profiles untouched).

### Fixed
- Timer calibration jitter is measured with a **waitable timer** (same family as the live chart), not `SpinWait`.
- **Power apply never writes DC indexes** for min/max CPU and ASPM — those persisted on battery and cooked laptops. On DC, scheme switch is skipped.
- Core parking **never pins 100% cores on DC** (50% min cores on battery).
- **HAGS off by default** (Gaming / Max). Audit no longer treats HAGS-off as a problem; when HAGS is on, it notes possible extra input lag.
- **Working-set trim off by default** (RAM-cleaner hitching).
- Process-priority plugin no longer raises AntiLag itself to High (WebView2 shares the process); default off; only listed game executables.
- Removed dead `AntiLagNext.Native.dll` P/Invoke (C++ stub gone since 1.2.0).
- Localization smoke test looks at Photino `wwwroot/i18n`, not the deleted WPF path.
- CI / release / hard-test now run **Infrastructure.Tests** and **check-i18n.ps1**. i18n pack mismatch is a failure.

### Changed
- Product version **1.4.0**.
- Power “What changed” detail: AC-only min CPU / ASPM.

---

## [1.3.1] — 2026-07-19

**Theme: Patch polish** — tray exit, latency chart responsiveness, false “app not responding”, language toggle geometry.

### Fixed
- **Tray Exit**: «Exit» from the tray menu now marshals `Close` onto the Photino UI thread (tray runs on WinForms STA) and hard-exits after 1.5s if close is swallowed — process no longer can stick with only a tray icon.
- **Latency chart toggle**: turning the monitor off/on no longer freezes the UI for ~1–2s. Host `setChart` no longer does synchronous settings save + full `BuildUiState` under `EngineOpLock` on the Photino message thread (that blocked `getMetrics`). UI flips the chart optimistically; settings persist in the background.
- **Chart after display sleep**: on `visibilitychange` (monitor/window wake), metrics poll re-arms immediately so the chart returns without waiting for a stalled timer.
- **Status «Нет ответа приложения» / App not responding**: false positives during Enable/Reset — `getState` no longer waits forever on `EngineOpLock` (returns lightweight busy snapshot after 300ms). Drift/Audit registry scans are cached (~12s) so the 8s poll does not freeze the Photino message loop. UI only shows the timeout after real host silence (not while busy, not if metrics still arrive, not on a single flaky fail).

### Changed
- Product version **1.3.1** (`Directory.Build.props`, Inno, UI label, updater UA).

---

## [1.3.0] — 2026-07-18

**Theme: Trust & Clarity** — understand Enable, measure effect, fix Health safely, export diagnostics, polish RU/EN.

### Added
- **First-run wizard** (3 steps): what the app does, what it does not, how to start safely (`al_onboard_v2`).
- **What changed** panel after Enable — localized titles, area, risk pills, reboot hint (`ApplyChangeSummary` + builder); **Hide** / **Show** chip (collapse survives language switch).
- **Before / After** latency comparison: true **median over a sample window** (≥12 chart points / ~3 s before enable; 1.5 s settle + ~3 s collect after; shows sample counts).
- **Health → Fix recommended** — Safe catalog fixes + reapply drifted **desired-state only** (one CTA).
- **Audit findings grouped by area**; “Аудит системы” / “System audit” as one section title; hide redundant single System subgroup.
- **Export diagnostics** zip (redacted settings, audit, drift, logs) from Logs + Settings; opens folder in Explorer; keeps last **15** archives.
- **Single UI instance** — second launch focuses the existing window (including from tray) instead of spawning another.
- Models: `ApplyChangeSummary` / `ApplyChangeItem`; `AuditFinding.Area`; optional `OperationResult.Code`.
- IPC: `fixRecommended`, `exportDiagnostics`, `completeFirstRun`; apply reply includes `changeSummary`.
- Tests: ApplyChangeSummary builder, audit areas, diagnostics export, empty desired-state reapply safety.

### Fixed
- Before/After no longer treats a single last value as a “median”.
- Chart **Y scale** fixed rungs **200 / 500 / 1000 / 2000 / 5000 / 10000 / 15000 µs** (was max 5000).
- Peak / metrics wire ceiling **15 ms**; probe glitch clamp **20 ms** so real spikes above 10 ms stay visible.
- Bottom bar no longer shows false “app not responding” during long Enable/Health work — shows **Working…**.
- Chart keeps polling during apply/revert/health (`keepChart`) for BA sampling and responsive UI.
- **Full RU localization audit**: natural copy, Health/wizard/diagnostics/tags, first-paint HTML fallbacks in Russian; EN/RU key parity.
- Health Fix recommended: success = audit **and** drift; empty desired-state skips useless drift backup session.
- Drift **reapply** never mass-writes the full catalog when desired-state is empty.
- Diagnostics: Explorer only for paths under diagnostics dir; reject path metacharacters; prune old zips.
- Engine messages English-stable (backup / Win32 / GameMode defaults) so EN UI does not show raw Russian CLR text.
- `fixAudit` / Fix recommended use typed `FixOpResult` (no reflection on anonymous objects).
- Single-instance recovers from **abandoned mutex** after a crash; second launch retries focus while the main window is still starting.

### Changed
- Product version **1.3.0** (`Directory.Build.props`, Inno, UI label, updater UA).
- Dashboard order: **latency monitor + three status cards first**; Enable CTA; then BA / What changed / update banner.
- Health primary CTA: Fix recommended; other actions secondary.
- Onboarding storage key `al_onboard_v2`.

### Security / trust
- Diagnostics export local-only (no cloud); settings redacted; no full backup payloads.
- Drift reapply limited to previously owned desired-state entries only.
- (Inherits 1.2.2 allowlists: registry path boundary, update URL/PE/size, IPC cmd allowlist, restart confirm.)

### Docs
- Expanded this changelog entry to cover the full 1.3.0 landings (feature + polish + audit + single-instance), not only the first feature commit.
- README refreshed for 1.3.0 (honest scope, features table, security, build versions, single-instance / diagnostics / Health).

---

## [1.2.2] — 2026-07-18

### Security
- **Registry restore allowlist** requires a path boundary after each prefix (blocks sibling-key bypass such as `SOFTWARE\AntiLagNextEvil`).
- **Update download** always uses the canonical Setup URL for version+RID (ignores remote `browser_download_url` / asset name).
- Download host allowlist tightened: only `github.com/…/releases/download/*.exe` and official GitHub CDN hosts — **not** `raw.githubusercontent.com` or arbitrary `*.githubusercontent.com`.
- Reject download redirects outside the allowlist; **120 MB** size cap; **MZ/PE** header check before launching Setup.
- Release / open-URL shell opens only allowlisted HTTPS GitHub pages for this repo (no `file:` / foreign hosts).
- **`restartPc` IPC** requires `confirmed: true`; `shutdown.exe` resolved under System32 (PATH hijack mitigation).
- External plugins: reject **id collision** with built-in plugins; schtasks TR rejects unsafe exe path characters.

### Fixed / reliability
- Sanitize settings on load: clamp monitoring interval, backup count, UI culture, profile timer targets and pre-rendered frames.
- Profile apply clamps `TimerTargetMs` before `NtSetTimerResolution` tuning.

### Changed
- Product version **1.2.2**.

---

## [1.2.1] — 2026-07-18

### Fixed
- **Update check** prefers **github.com Atom** first (many networks poison/block `api.github.com`); API is optional fallback with known-good IPs.
- Update errors are **localized** (EN/RU) via stable error codes — no more Russian Win32 socket text on the English UI.
- **Settings line no longer shows a fake network error** after a successful “up to date” check (`LocalizeUpdateError` only when `Error`/`ErrorCode` set).
- Failed check no longer shows «You are up to date» next to a real error.
- **Latency chart** no longer freezes while «Check for updates» runs (`busy` + `keepChart`).
- Failed update checks no longer throttle the next startup check (6 h).
- Check reply no longer fails the whole flow if `BuildUiState` throws after a successful check.

### Changed
- Product version **1.2.1**.
- Constructed Setup download URLs when asset list is unavailable: `AntiLagNext-Setup-{ver}-win-{rid}.exe`.

---

## [1.2.0] — 2026-07-18

### Added
- **In-app auto-update** from GitHub Releases (check + silent Inno Setup install).
- Settings → Updates: check / install / open Releases; dashboard banner when a newer version exists.
- Startup update check (throttled, 6 h) without blocking UI.

### Fixed
- Inno reinstall no longer prompts «folder already exists» (`DirExistsWarning=no`, `DisableDirPage=auto`).

### Changed
- Product version **1.2.0**.
- Stack cleanup: removed one-off **Python** scripts, optional **C++/CMake** native stub, legacy **WPF** `AntiLagNext.App` (Photino UI is the only GUI).

### Notes
- Silent update works for **Program Files** installs; portable zip opens Releases for manual Setup.
- Silent flags: `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS`.

---

## [1.1.0] — 2026-07-17

### Added
- **System health** Photino page (Audit + Drift): scan latency registry settings and desired-state drift.
- IPC commands: `getDrift`, `getAudit`, `reapplyDrift`, `fixAudit` (safe-only or all CanFix findings).
- Compact `drift` / `audit` summaries on `getState` for nav badges.
- i18n keys (`nav.health`, `health.*`, audit titles) for EN and RU.
- **TweakCatalog** (Winrift-inspired latency registry pack) applied with Gaming / Max / Office profiles.
- **Phase 3 tweaks:** TCP Nagle hygiene (`TcpAckFrequency`, `TCPNoDelay`), input sticky/toggle keys, mouse accel off.
- **NVIDIA** multi-path `RmGpsPsEnablePerCpuCoreDpc` on Gaming/Max when GPU low-latency is on.
- **Max Performance:** optional GPU preemption off (aggressive; reboot may be required).
- Chart **fixed Y-scale** rungs (200 / 500 / 1000 / 2000 / 5000 µs); click scale to lock.
- Area-line chart rendering (smoothed display only).
- QA smoke checklist: `docs/QA_SMOKE.md`
- i18n parity script: `scripts/check-i18n.ps1`
- Unit tests: registry snapshot on missing values; Infrastructure.Tests project.

### Fixed
- **Peak (1 min)** no longer climbs forever to absurd values (rolling 60 s buckets; UI no forever `Math.max`).
- Registry snapshot no longer throws on **missing** values (`GetValueKind`) — Health Fix / catalog apply.
- Partial catalog apply reports success with skip details; UI shows last Health result panel.
- Chart Y-axis no longer continuously re-zooms (discrete rungs + hysteresis).

### Changed
- Product version **1.1.0** (`Directory.Build.props`, installer, UI label).
- `ext.registry.tweaks`: NetworkThrottling default **off** (owned by catalog) to avoid dual-writes.
- Setup package name: `AntiLagNext-Setup-1.1.0-win-x64.exe` (and other arch).

### Docs
- Architecture notes for TweakCatalog, DesiredState, Drift, Audit, health IPC, peak metric, chart scale.

---

## [1.0.3] — 2026-07-15

### Fixed
- Sidebar brand logo: removed the square frame behind the mark; logo uses transparent background and `object-fit: contain`.
- Brand row alignment with navigation (consistent padding and spacing).
- Application version shown in the UI title bar is **1.0.3** (no longer a static `1.0` label).
- Product version unified across assembly, Photino UI, CLI, and Inno Setup installer.

### Changed
- Product version set to **1.0.3** via `Directory.Build.props` (`Version` / `AssemblyVersion` / `FileVersion` / `InformationalVersion`).
- Setup package naming includes version, e.g. `AntiLagNext-Setup-1.0.3-win-x64.exe`.

### Notes
- Install over a previous build (or uninstall first) so Programs and Files pick up **1.0.3**.
- Close any running `AntiLagNext.exe` before installing if files are locked.

---

## [1.0.2] — 2026-07-10

### Fixed
- **Active profile** title follows the in-app RU/EN language toggle (not the OS/host culture).
  - Russian UI: e.g. «Игровой»; English UI: e.g. «Gaming».
- English language pack: profile card labels no longer leak Cyrillic when **EN** is selected.
- **Auto-apply on startup** no longer re-enables optimization after the user clicked **Disable** / **Reset all**.
  - Auto-apply only if the user previously enabled optimization **and** left it ON (`ActiveState`).
  - Clear auto-apply preference after a successful revert; log skip reasons.

### Added
- Settings **schema v2** migration: legacy Russian built-in profile names → stable English keys; ensure Max Performance profile exists.
- Localization for known engine / log messages (ProfileService / settings flows).
- Accessibility: `aria-live` / `aria-label` on the Active profile card.
- Photino i18n smoke tests (EN pack must not contain Cyrillic profile labels).
- Self-contained Setup helper script (`scripts/build-setup-selfcontained.ps1`).
- `docs/IMPROVEMENTS.md` backlog notes.

---

## [1.0.1] — 2026-07-10

### Added
- **Inno Setup** installers (`Setup.exe`) for Windows (multi-arch release pipeline).
- CI: install Inno Setup from the official portable release (not Chocolatey).
- Release packaging for Setup artifacts on tags `v*`.

### Fixed
- CI: Inno Setup (`ISCC`) help exit code no longer fails the workflow.
- Checkout / .NET setup actions updated for current runners.

### Changed
- README header/badge polish (centered product layout).

---

## [1.0.0] — 2026-07-10

First **public** release. Developer: [swd3k](https://github.com/swd3k).

### Added
- **Photino** desktop UI (WebView2) as the primary host for end users.
- **CLI** (`AntiLagNext.Cli`) for scripting: apply / revert / status (including silent modes).
- Optimization profiles: **Gaming**, **Office**, **Max Performance**.
- System tweaks via Win32 / registry (scoped):
  - Timer resolution hold
  - Power plan tuning
  - Game Mode / DVR / HAGS-related options
  - GPU low-latency registry paths (where applicable)
- **JSON backup** before mutations; optional **System Restore** point when available.
- **Reset all** / CLI `--revert` to restore prior state from backup.
- Live **scheduling-latency** chart (µs proxy — not network ping, not kernel DPC).
- Plugins panel (core + experimental stubs; experimental modules do not change the system in MVP).
- RU / EN localization packs.
- Tray minimize, optional **Start with Windows** (Task Scheduler, explicit confirmation).
- Multi-arch publish: **win-x64**, **win-x86**, **win-arm64** (UI + CLI portable zips).
- GitHub Actions: CI on push/PR; **Release** workflow on tags `v*` (publish zips / release notes).
- Security baseline: registry restore allowlist, safe service-name allowlist, elevated-by-design UAC.
- MIT license, README, SECURITY notes.

### Fixed (pre-public hardening, included in 1.0.0)
- Latency probe under load: multi-sample median/max, high-priority long-running probe thread, less UI self-noise.
- Backup path traversal guard; stricter registry restore parse / allowlist.
- Invalid power GUID / timer caps normalization (early WPF-era fixes carried into the product core).

### Notes
- Clean-room successor to the *ideas* behind AmbitiousPilots/AntiLag (**not a fork**).
- Unofficial tool; not affiliated with game publishers or anti-cheat vendors.
- Builds are typically **unsigned** — SmartScreen may warn.

---

## [Unreleased] / pre-1.0.0 (development, 2026-07-09)

Internal history before the first public tag (for completeness):

### Added
- Initial solution: Core, Infrastructure, **WPF** app shell, native stub, unit + Win32 smoke tests.
- Dashboard, monitoring, profiles, backups, settings, tips views.
- Publish scripts and early Inno script.

### Changed
- Full UI redesign from the antilag-next-dashboard mockup (zinc/cyan shell, live chart, bilingual layout).
- Preparation for public GitHub (docs, banner, release workflow).

---

## Version map

| Version | Date       | Highlights |
|---------|------------|------------|
| **1.4.1** | 2026-08-22 | SHA256 Setup verify, System32 tools, chip logo in app |
| **1.4.0** | 2026-08-22 | Win11 global timer, AC-only power, HAGS/RAM-trim off, CI tests + SHA256 |
| **1.3.1** | 2026-07-19 | Patch: tray Exit, chart toggle IPC, false “app not responding” |
| **1.3.0** | 2026-07-18 | Trust & Clarity (full): wizard, what-changed, true BA median, Y 15k µs, Health fix recommended, diagnostics, RU i18n audit, code harden |
| **1.2.2** | 2026-07-18 | Security: registry prefix boundary, update download hardening, IPC confirm reboot |
| **1.2.1** | 2026-07-18 | Atom-first update check, EN error i18n, no fake network error on success |
| **1.2.0** | 2026-07-18 | In-app auto-update, Inno silent upgrade, stack cleanup |
| **1.1.0** | 2026-07-17 | Health/Audit/Drift, TweakCatalog, Peak fix, chart scale, NVIDIA DPC |
| **1.0.3** | 2026-07-15 | Version branding, logo/UI polish, Setup name with version |
| **1.0.2** | 2026-07-10 | Profile i18n, auto-apply after Disable, settings migration |
| **1.0.1** | 2026-07-10 | Inno Setup installers + CI packaging |
| **1.0.0** | 2026-07-10 | First public Photino UI + CLI multi-arch release |

---

## Links

- Repository: https://github.com/swd3k/antilag-next  
- Releases: https://github.com/swd3k/antilag-next/releases  
- Security: [SECURITY.md](SECURITY.md)

<!-- release-notes-source -->
