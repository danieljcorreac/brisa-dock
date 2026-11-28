# Architecture

- `src/Brisa.Core`: configuration, models, state rules, usage providers, calendar processing and calculations independent of WinUI. Related code is grouped by domain.
- `src/Brisa.WinUI`: dock, feature panels, shared UI, diagnostics and Windows/Shell/audio adapters. `App` and `MainWindow` are the entry points.
- `src/Brisa.Bridge`: Claude Code statusLine bridge that writes local usage snapshots.
- `src/Brisa.Usage`: dependency-free quota parsing and data types shared by Core and the bridge.
- `src/Brisa.Windows`: Windows-specific adapters, including DPAPI access for the existing opt-in Claude Desktop provider.

The usage feature's `UsageData` owns reading state, polling budgets, history and alert delivery without depending on UI controls. `UsageService` handles panel and tile presentation and reacts to reading changes.

For the local Claude Code cache, file notifications mark the reading dirty rather than starting work on the watcher thread. Scheduled reads coalesce those notifications under the existing quota budget. A 45-second fallback checks for missed notifications; if watching fails, the original scheduled reads continue.
- `tools/Brisa.Setup`: per-user setup with an embedded, validated archive and no account credentials.
- `tests/Brisa.Tests`: xUnit Core cases with deterministic fixtures for upstream providers and persistence.
- `tests/Brisa.Checks`: diagnostic probes and the simulated Codex subprocess.
- `tests/*.Checks.ps1`: isolated installation, update, rollback and distribution verification.
- `scripts`: build and release orchestration; deployment sources live in `scripts/deployment`.

See [layout](LAYOUT.md) for the feature directories and generated files.

`SettingsStore` owns local persistence. Preferences stay in `dock.json`; replaceable quota history and weather cache move to `dock-cache.json` beside it. Legacy inline caches are copied on load before the next settings write drops the inline fields. When both copies exist, as after running an older version that writes the inline fields again, loading merges them: quota samples are combined without duplicates in time order under the usual limit, and the newer weather reading for the selected location wins. Recoverable cache failures go to the host's diagnostic log through an injected callback. `SettingsSaveQueue` receives serialized snapshots on the UI thread, coalesces writes off that thread, and flushes before close, lifecycle checkpoints, backup operations and maintenance. `SettingsBackup` keeps both preference and cache values in portable backups and preserves the installation's connections during restore. Updates and rollback handle application payloads separately from user data.

Core declares widget descriptors in one file per feature domain and `WidgetCatalog` assembles them from an explicit domain list. In WinUI, one `IWidgetModule` per domain binds those descriptors to factories over narrow dock capabilities for preferences, panels, notifications, work, window services and tile building. `WidgetRegistry` checks factory coverage at startup, tracks active tiles and applies cadence only to scheduled updates; explicit refreshes run immediately. It isolates recoverable build, tick and tile-to-panel failures, and records tick timings by widget. See the [widget guide](WIDGETS.md) for composition and lifecycle.

Feature owners keep system metrics, weather, media, sound, tasks, notes, sessions, calendars, quota usage and the application library separate. Calendar reminders and productivity sessions outlive tile visibility. Core evaluates which reminders are due; WinUI handles notification and persistence. Tasks, sessions, calendars and quota usage implement `IResidentFeature` and are created at startup; other features are created on first use. Usage polls no provider and watches no file unless a quota tile is active or a quota panel is refreshed. Media follows the current session's property and playback events, marshalled to the UI dispatcher, and polls every 10 seconds only as a backup that also finds new sessions; it does either only while the media tile or panel is active. The sound panel reads its output and application volumes every 2 seconds only while that panel page is visible; the sound tile does not poll. `MainWindow` owns window geometry, editing, panel navigation and dock-integrated application interactions. `DockTickDispatch` runs periodic callbacks in order around widget and panel updates and pauses tile work during suspension, session lock and while the dock is hidden. Running-window refreshes replace only the applications tile and remeasure the dock.

`Ui`, `QuotaMeter` and `PanelAnchor` centralize presentation and navigation positioning. Background sources cannot duplicate in-flight work; usage providers have separate polling budgets. Old snapshots never become invented zero-percent readings.

Native adapters handle desktop reservation, the notification area and shortcuts. The preferred monitor is distinct from a temporary recovery monitor. Native-message simulations do not prove real hardware reconnection behavior.

Native interop follows one rule. Use CsWin32 (`Platform/NativeMethods.txt`) for plain Win32 functions, structs and constants whose signatures it can generate. Write a `LibraryImport` declaration in `Platform/*NativeMethods.cs` only when CsWin32 cannot express the call or the project needs a narrower, hand-controlled signature. Keep native declarations in `Platform/` (or `Brisa.Windows` for DPAPI), never beside feature code, and do not migrate working declarations from one style to the other. Three `DllImport` declarations remain in `DesktopUtilityNativeMethods.cs` because they return COM interfaces marshaled at run time (`MarshalAs(UnmanagedType.Interface)`), which source-generated marshaling does not provide for the existing interface projections.

The notification-area quick menu has its own `TrayMenuWindow`. Its screen anchor comes from `Shell_NotifyIconGetRect`, with a cursor fallback, and `TrayMenuLayout` fits it to the anchor monitor. Opening the menu never uses or repositions the dock's XAML root. Selecting a dock-related command explicitly reveals the dock and opens the associated panel there.

Setup keeps its entry point, presentation (`SetupWindow`/`SetupControls`) and existing installation backend separate. Owner-drawn controls retain native button/checkbox accessibility and keyboard behavior; Windows supplies the outer rounded window corners. Safe preview states exercise layout without installing files.

Panels dismiss on activation loss without returning focus to the dock. File/folder pickers go through `PickForPanel`, which owns them from the visible panel and holds a dismissal lease only for the picker operation. Deactivation from owned native popup windows is ignored; stale queued content layout work is invalidated on dismissal. Explicit close and Escape retain dock keyboard focus restoration.
