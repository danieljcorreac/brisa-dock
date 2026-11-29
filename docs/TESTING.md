# Verification

## Automated checks

Run the C# formatting check from the repository root before the Core checks:

```powershell
dotnet tool restore
$sources = @(git ls-files -- 'src/*.cs' 'tests/*.cs' 'tools/*.cs')
dotnet csharpier check @sources
```

```powershell
dotnet test --project tests/Brisa.Tests -c Release
pwsh -File scripts/Build-Brisa.ps1
pwsh -File tests/Update.Checks.ps1
pwsh -File tests/Deployment.Checks.ps1
pwsh -File scripts/Test-Repository.ps1
pwsh -File tests/Distribution.Checks.ps1
```

The solution also builds with `dotnet build Brisa.slnx -c Release -p:Platform=x64`; runtime-specific publishing stays in the per-project build script.

Update and deployment checks default to `artifacts/build`; pass `-SourceDirectory` and, for update checks, `-BaselineDirectory` to use another isolated package. They must not depend on `local/app`.

Codex protocol checks use the check executable as a simulated service. They need no account and never start conversations. Claude failures use fictitious credentials and an in-process HTTP handler.

`dotnet test` uses the .NET SDK's Microsoft.Testing.Platform runner. Each xUnit test covers one case and owns its inputs and assertions; tables of cases are `[Theory]`s and shared setup lives in helper classes beside the tests, with test files grouped by topic. To run one domain without executing the others, use `dotnet test --project tests/Brisa.Tests -c Release -- --filter-class Brisa.Tests.DockTests`.

Update and rollback tests create `qa` directories, file locks and inert metadata. They do not register the user's applications. Deployment tests may create Shell shortcuts only in their isolated directories.

After `scripts/New-ReleasePackage.ps1`, run `tests/Distribution.Checks.ps1 -RequireRelease` to verify installer/ZIP hashes and embedded payload validation. A child Windows PowerShell with an empty PATH verifies self-contained installation without global .NET, user registration or personal data import.

## Interface

Use `pwsh -File scripts/Start-Brisa.ps1 -Review`. It launches the isolated build with `--check-visual --review-fixtures`. `--review-claude` combines with `--review-usage-error`, `--review-usage-empty` or `--review-usage-expired`; `--review-usage-loading` shows a query under way over a 40-minute-old Claude reading and a first Codex query, `--review-usage-stale` ages the Codex reading by 18 minutes, `--review-usage-missing` shows a missing Claude Code bridge reading and a missing `codex.exe`, and `--review-bridge-missing` makes the bridge setup page report that `bridge/BrisaBridge.exe` is absent. `--review-usage-delayed` shows a Claude connection that got no reading within its deadline. "Conectar Claude" under review fixtures reads nothing on the computer and says that this mode does not query Claude; `--review-claude-found-code`, `--review-claude-found-desktop` and `--review-claude-found-none` simulate what it finds (a found source shows sample percentages labelled as such), and with `--review-usage-slow` the search takes 1.5 seconds so the "Buscando tu cuota…" state can be observed. `--review-usage-slow` also makes a manual check from the Claude, ChatGPT or AI limits panel take 1.5 seconds without asking any provider, so the button's "Comprobando…" and then "Recién comprobado" can be observed. `--review-weather` chooses Valencia with a current reading, `--review-weather-stale` the same reading 45 minutes old (weather is stale after 30) and `--review-weather-pending` its first query under way; none of them asks Open-Meteo. `--review-world-yesterday` starts the dock's clock at 07:30 UTC of the current UTC date and keeps it running, and chooses Honolulu (UTC−10) for world time, so the tile and panel show "AYER" for any local offset from UTC−07:30 to UTC+14:00; every other widget follows the same shifted clock. `--review-backups`, `--review-health` and `--review-app-manager` open other panels.

To review high contrast without changing the Windows setting, add `--review-high-contrast` (the colors of "High Contrast Black": black, white, cyan highlight, green gray text) or `--review-high-contrast-light` ("High Contrast White": white, black, purple highlight, dark red gray text). They feed fixed system colors through the same path Brisa uses for the Windows high-contrast colors and need the default "Seguir la accesibilidad de Windows" setting. WinUI's own controls (check boxes, sliders, combo boxes) keep their normal light or dark theme under these flags, because only a real Windows high-contrast theme switches their resources; check those with a coordinated session.

For README screenshots, add `--review-docs --review-app-manager` or `--review-docs --review-appearance` when launching the test executable directly. `--review-light` starts the light theme. These flags only act in fixture mode, set isolated sample data and do not read accounts. Capture the test window without the desktop or floating tooltips.

To see a particular set of widgets, write `qa-data/dock.json` in a temporary copy of the isolated build before launching (for example `{"Widgets":["music","weather"]}`; ids from `WidgetIds`, enum values lowercase). For a media tile with a session, run `tests/Brisa.MediaProbe` with `--hold <n>` and never invoke transport on other sessions. Look at the captured windows for cut-off or colliding text in both themes; `--review-docs` replaces the dock with its fixed layout.

`--endurance` records local measurements every ten seconds in test mode. Report duration, open pages and whether real services were used. Never publish account caches or configurations.

Endurance samples and exported health JSON include `WidgetTicks`: each active widget's sample count, mean, maximum and tick suspension status since its tile was built. A smoke launch checks that the isolated process survives and emits diagnostics; it does not check appearance, keyboard interaction or accessibility.

The application writes error, background, window and endurance diagnostics to `data/logs` (or `qa-data/logs` in review mode). Append-only logs rotate at 256 KiB; the window diagnostic is a single replaced snapshot.

Run the isolated build with `--check-visual --review-fixtures --check-ui-failure-budget` to exercise the shared UI failure limit without touching normal settings. The fixture injects two failures through the UI action wrapper and two from a timer tick that reach the global unhandled-exception handler. The process should exit after the fourth failure, flush the queued settings and report `{"Attempts":4,"Persisted":true,"Unhandled":2,"Exited":true}` in `qa-data/logs/brisa-ui-failure-check.jsonl`; the two timer failures are also written to `brisa-error.log`.

Run the isolated build with `--check-visual --review-fixtures --check-window-events` to check delivery of native show, hide, title-change, and destruction events for a fixture window. The result is `qa-data/logs/brisa-window-event-check.jsonl`. This probe does not switch the foreground application.

Run the isolated build with `--check-visual --review-fixtures --check-widget-scale` to compare 28 and 200 synthetic WinUI tiles through the production registry. The probe builds and lays out each row, then forces 20 ticks with changing values. Read `qa-data/logs/brisa-widget-scale.jsonl` for build time and tick time per tile. The probe does not add widgets to the catalog, measure desktop rendering, or start provider polling.

`tests/Brisa.MediaProbe` publishes a muted, silent media session of its own, titled "Brisa · Verificación silenciosa" by the artist "Prueba local". Without arguments it checks pause, play, seek and toggle on that session. With `--hold <n>` it keeps the session published and renames it `n` times, seven seconds apart, printing each change time as JSON, so an isolated build with the media panel open can show how quickly a property change reaches the panel. It never controls other sessions.

Review a normal state, a relevant empty/error state and a second theme/scale for UI changes. An accessibility tree alone does not prove visual quality. Quota bars must not restart animation for identical percentages.

## Coordinated physical checks

Monitor/audio disconnection, global DPI changes, suspension, Explorer restart and audible Narrator verification need an agreed user session. Policies and geometry can be checked in isolation; do not describe those checks as physical verification.

## Tray and setup review

`BrisaDock.exe --check-tray-placement` registers a temporary notification icon and opens a separate menu beside its Shell rectangle. Its hidden diagnostic owner is placed on the secondary monitor when present. The report verifies that the menu stays in the anchor monitor's work area while the owner stays unchanged. It does not move the user's dock or change display settings. `--review-tray-menu` leaves the isolated menu open with inert commands for visual inspection.

Setup supports `--review`, `--review-error`, `--review-success`, `--review-busy`, `--review-primary` and `--review-secondary` for safe visual checks with an example path. Preview mode never runs the installer. It records its own DPI and control bounds in `brisa-setup-review.json` beside the test executable. The normal installation flow remains available only outside preview mode.

## Headless release checks

`Brisa-Setup.exe --check-layout` validates the supported window sizes and installation busy-state controls without showing a window or sending input. This complements earlier visual observations; it does not replace screenshots or physical accessibility checks.

`dotnet run --project tests/Brisa.Checks -c Release -- github-update-probe <installed-version> <isolated-cache>` exercises the production metadata/download verifier against the fixed repository. It never installs or opens the dock. A newer published stable release must exist to exercise downloading. The regular checks use inert HTTP/archive fixtures for invalid metadata, downgrades, prereleases, incorrect digests, truncated downloads and extraction cleanup.

For panel dismissal changes, verify an actual click into another window, reopening a different widget, internal navigation, Escape, and opening/cancelling an owned file/folder picker. The clicked application must keep focus. Repeat with light or reduced-motion fixtures. Do not treat a programmatic activation simulation as evidence of a physical mouse click.
