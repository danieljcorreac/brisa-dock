# Changelog

Changes describe their effect for users and contributors. Tagged versions come from `main`; entries marked as local candidates are not published Releases.

## [Unreleased]

No additional changes recorded.

## [0.20.0] - 2026-11-29

### Changed
- The storage panel chooses the drive with cards instead of a drop-down list: each ready drive shows its letter, volume label, free of total space and a thin usage meter (with "Poco espacio" when space runs low), and the selected card is outlined and checked. The cards form a radio group: arrow keys, Home and End move the selection, the selected card has the initial focus, and each is announced as, for example, "C:, Sistema, 758 GB libres de 1,8 TB, seleccionada". A saved drive that is disconnected stays visible as "(no disponible)".
- The music tile is rebalanced: its artwork and text start one inset from the left edge, the play/pause button sits one inset from the right edge as a round 30 × 36 target, vertically centred, with a clear gap after the text; the title and artist still end in an ellipsis within the tile's width. Without a session the disabled play button shows only its dimmed glyph.
- "Buscar o abrir" lets you choose the web search engine: Bing (the default, as before), Google, DuckDuckGo or Brave, as compact choice cards under the search button that the arrow keys move through. The choice is saved with the search widget's options, and the hint ("Intro busca en la web con Google, en tu navegador.") and the button ("Buscar con Google") follow it; the search box keeps the initial focus. Queries are encoded as a single value for every engine.
- Quota bars in the Claude, ChatGPT and AI limits tiles and panels are colored by usage: green below 60 %, amber from 60 % and red from 85 %, where the "casi al límite" warning sign and text still appear, so color is never the only cue. The new green, amber and red tokens keep at least 3:1 against the meter track and the tile and panel surfaces in both themes; high contrast keeps the system highlight color. A previous reading keeps its level color, dimmed. Providers are told apart by their logo and name, and the aggregate tile's numbers now use the text color.
- The notes panel is now a list with an editor instead of a picker and one text box. The list shows each note's title, a one-line preview and when it was last changed, with a prominent "Nueva nota" button, a "Notas / Archivadas" switch and, past eight notes, an accent-insensitive search. Choosing a note opens it in an editor with a back button ("Notas", also Escape) that saves and returns to the list on that note; each row's "…" menu archives it (with "Deshacer") or, in the archived view, restores it or deletes it after a confirmation. With no notes, the panel opens straight in a new note. Saving, the 100-note and 10,000-character limits and the stored format are unchanged.
- Claude connects with one button, "Conectar Claude", on the panel and on the tile's not-connected face, like the ChatGPT widget. It looks on this computer for a Claude Code bridge reading, then for Claude Desktop's local history, uses the first it finds and says where readings come from ("Lectura desde Claude Desktop"); otherwise it explains in one sentence what is missing and offers the next step ("Configurar puente" or "Descargar Claude Desktop"). The manual choice moved to "Conexión y opciones › Elegir otra fuente". Saved sources and consent are kept, and the Desktop direct query is never turned on automatically.

### Fixed
- A dock narrower than its tiles can be scrolled with the mouse: the wheel moves it sideways (about one compact tile per notch), and a small chevron at each end that still hides tiles ("Desplazar el dock a la izquierda" / "…a la derecha") pages it by about one window width, over a soft edge fade. Moving keyboard focus to a hidden tile brings it into view clear of the chevrons, Home and End go to the first and last tiles, and a panel opened from a partly hidden tile points at its visible part. Reduced motion jumps instead of scrolling smoothly; high contrast drops the fade and keeps the outlined chevrons.
- Claude could stay on "Pendiente de lectura" after choosing a source: a check dropped because another refresh was running or because of the manual-check budget was never retried when no Claude tile was on the dock, and review fixtures never answered at all. A connection now shows its reading or, within 35 seconds, the reason and the next step; review fixtures say "Datos de ejemplo: en este modo no se consulta a Claude.".

## [0.19.2] - 2026-11-28

### Changed
- Review fixtures can show states that were hard to catch: `--review-usage-slow` makes a manual quota check take a visible moment, `--review-weather`, `--review-weather-stale` and `--review-weather-pending` show a chosen city with a fresh, stale or pending reading without asking Open-Meteo, and `--review-world-yesterday` shows world time on the previous day through a shifted review clock (see `docs/TESTING.md`).
- A pen drags a pinned shortcut on the dock like the mouse does, onto another shortcut to group them or onto a group to add it. Touch still pans the dock from a shortcut, a tap opens it and press-and-hold opens its menu, which offers the moves; a locked dock pans with the pen too.

### Fixed
- Press-and-hold on a pinned shortcut with touch or pen opens only its menu; lifting the finger or pen no longer also opens the shortcut.
- The Claude Code bridge setup page shows the quotes inside the bridge command as `\"` instead of `"`, and keeps accented letters in the paths as written; the copied configuration is still valid JSON.
- `tests/Brisa.MediaProbe` publishes its artist ("Prueba local") with the title, so the music tile shows "title · artist" for the probe session instead of an empty artist; the player's command manager no longer overwrites it.

## [0.19.1] - 2026-11-28

### Fixed
- Widgets can be reordered by touch and pen while organizing the dock, and shortcuts by dragging their handle in the applications page; the dock and the list no longer pan instead. Panning from elsewhere still scrolls them.
- World time names the place as the Windows zone list spells it ("TOKIO", "PARÍS"), falling back to the zone's own city name when the list does not include it.
- "Buscar o abrir" checks a typed local path after a pause in typing and its hint says "No se encuentra esa carpeta o archivo." before Intro is pressed; network paths are still checked only when opened.
- "Añadir accesos" opens with its search box focused, also while the application list is still loading, instead of leaving focus on the panel.
- "Añadir accesos" shows the installed applications when it is the first panel opened after Brisa starts, instead of staying on "Buscando aplicaciones en este equipo…" when the list was already read in the background. "Editar acceso" no longer waits forever on "Buscando ventanas…" for the same reason.
- Closing one window from the window previews panel no longer closes the whole panel while the application still has other windows: refreshing the dock's application tiles no longer takes focus from the open panel.
- The timer and focus countdowns round the remaining time up to whole seconds, so they reach 00:00 when the time is up instead of showing 00:00 "En marcha" for about a second first.
- An empty task list says what is empty: every task archived under "Todas", no pending, completed or archived tasks, or no match for the search, instead of "No hay tareas que coincidan con este filtro." with no filter applied.
- The AI limits tile hides its "5 h / Semana / Fable" column headers while neither provider has a reading, so a disconnected or unconfigured state shows only its status lines.
- In the Claude panel, the highlighted "Configurar puente" step is announced as "Siguiente paso: configurar puente de Claude Code", so screen readers no longer hear two buttons with the same name.
- When the bundled bridge is missing, the Claude Code setup page disables "Copiar configuración" and explains that the configuration would not work until Brisa is reinstalled.
- In high contrast, meter bars and rings draw their track in the window color with a text-color outline instead of the gray-text color, so an empty ring no longer looks complete, low values stay readable and the fill never sits on a dark red track. Content tiles get a text-color outline so they stay distinct from the dock.
- A world time zone that this computer lacks is no longer replaced with UTC when Brisa starts: the tile and panel show "Zona no disponible" and the saved choice is kept, for example when settings come from another computer.
- In the light theme, the track of meter bars and rings (the focus ring among them) is a visible grey instead of nearly disappearing against the light background; every meter color stays clearly distinct from it.

## [0.19.0] - 2026-11-28

### Changed

#### Dock
- Dock tiles give brief press feedback, and hover follows the tile kind: application and dock-control icons magnify by the chosen amount, while widget tiles lift slightly instead of jumping.
- With reduced motion, button backgrounds (hover, press, the selected calendar day) change at once instead of fading.
- Every tile describes its current reading to screen readers and, with hover names on, in its tooltip; long tile values shrink to fit, and the music tile's idle message uses the artwork's width so "Sin reproducción" reads whole.
- Progress meters draw low values such as 3 % instead of nothing, skip changes too small to see, and meters, rings and the calendar's today marker follow high-contrast colors. In high contrast, choice cards such as the appearance options outline the selected option in the highlight color and the others in the text color instead of faint theme colors.
- Panels can choose where focus lands when they open (search box, volume slider, main button), and panels whose lists change height follow them without moving their anchor.
- Sizes and speeds use consistent units with a decimal comma, up to TB ("1,8 TB"); the 12-hour clock and world time show "9:05 AM" regardless of the Windows region format.
- Opening an address, settings page, folder or file that fails now says what could not be opened.

#### Applications
- Dragging a pinned shortcut lifts and fades it, outlines the shortcut or group under the pointer and says what releasing does ("Soltar para agrupar", "Soltar para añadir a Trabajo"); dropping on itself or on empty space does nothing, and the shortcut then returns to its normal size.
- The running mark under an app is 4 px high, follows high contrast and eases between the short and foreground widths; a running-only app that closes fades out. Running apps say "En ejecución" (and their window count) to screen readers and in the tooltip, keyboard focus stays on the same app when tiles are rebuilt, and an empty dock's add tile reads "Añadir aplicaciones".
- Closing a window from the window previews keeps the panel open: its card fades out, the rest close up, the subtitle updates and focus moves to the next window; the panel closes with the last window. Clicking a preview or its title activates that window.
- Running-application tiles are current as soon as a dock menu, drag or editor closes, and the first tiles no longer wait for the installed-application catalog. Title changes are read at most every 2 seconds; windows opening, closing or taking the foreground are read at once.
- The applications page is lighter and better ordered: one visibility card, "+ Crear grupo" beside "MIS ACCESOS", and rarer options under "Más formas de añadir" and "Iconos y aplicaciones abiertas". Unpinning a shortcut or ungrouping offers "Deshacer" (focus waits on it) instead of losing the arrangement. In "Añadir accesos", Intro pins the first match. Reordering shortcuts by dragging their handle keeps focus on the moved shortcut, and a new group (also one started by dropping a shortcut on another) opens with its name box focused.
- Folder quick view leaves out hidden and system files, sorts up to 5,000 items (folders first, then by name) before showing the first 200, waits for a pause in typing and follows the filtered list's height. Recent documents give up after 5 seconds with a short message. Shortcut placeholder icons are readable in the light theme.
- Group marks work out their members' windows once per change, shortcut targets are resolved once per group, each icon is decoded into one shared image, and the icon cache keeps the most recently used icons and retries failed ones after five minutes.
- Search is "Buscar o abrir" and says what Intro will do ("Abrir" for a path, web address, "shell:" location or "ms-settings:" page; "Buscar" otherwise). Paths accept %VARIABLES%, forward slashes and "Copiar como ruta de acceso" quotes; a missing path says so instead of being searched on the web, and paths are checked in the background. The on-screen keyboard tile also closes the keyboard and shows "ABIERTO" while open; neither tile refreshes on a timer.

#### AI quotas
- The Claude, ChatGPT and AI limits tiles describe every percentage, the next reset and whether the reading is a previous one ("Claude: 5 h 67 %, Semana 92 %, casi al límite. 5 h se restablece en 2 h 10 min · hoy 18:40."). Without percentages a tile says why ("Consultando…", "Desactivado", "Pendiente de lectura", "Configura el puente", "Falta codex.exe"). A previous reading shows its age ("Claude · hace 18 min") and stays marked as previous while a query runs over a reading older than 15 minutes or one whose window already reset. Windows at 85 % or more carry a warning sign and "casi al límite" ("al límite" at 100 %).
- Resets read the same everywhere ("Se restablece en 2 h 10 min · hoy 18:40"). The AI limits tile shows a small meter under each number, a row for "Conectar" or the failure reason, places a Codex window of another length in its position, and explains its "*" marker. A meter that becomes available appears at its value instead of filling.
- Claude and ChatGPT panels share one quota row design (also in the AI limits panel) with a state label and sign per state ("Conectado", "Lectura anterior", "Revisar conexión"…) and the reading time as "hace 3 min · 09:14". Refreshing says "Comprobando…" and then "Recién comprobado". Choosing the selected Claude source again only rechecks it, and only the next required step is an accent button ("Configurar puente", "Elegir codex.exe…"). "Conexión y opciones" opens by itself when the connection needs attention. The AI limits panel shows each provider's state and offers "Actualizar" or "Actualizar ambos". Quota alerts name "ChatGPT · Codex" and say when the window resets.
- Quota history shows the charts first at the panel's width with 0/50/100 labels and a dashed alert threshold, readings ten at a time with "Mostrar más", and the alert settings under "Avisos de cuota". The Claude Code bridge setup uses numbered steps, "Copiar configuración" confirms with "Copiado", the page warns when the bundled bridge is missing and shows its live state with "Comprobar ahora"; the direct-query consent groups its unchanged sentences under four headings.
- Quota providers (Claude Desktop history and direct query, the Claude Code bridge file and Codex CLI) do their file, decryption and process work off the interface thread with the same refresh limits, and a Codex executable change during a query no longer leaves the panel on "Consultando". The direct-query HTTP client is released on exit.

#### System and media
- CPU and RAM show a ring with a track that eases to new whole percentages (instantly with reduced motion) and switch to a warning color at 90 % and above; CPU shows "—" until its first reading and uses a short moving average. The system panel uses one layout for both cards.
- Battery says "Sin batería" on computers without one ("Sin lectura" when Windows does not answer), shows a bolt while charging and the saver line only when on. Storage is read in the background, so a sleeping disk or dead network share no longer freezes the dock; the panel lists drives asynchronously, marks a missing saved drive "(no disponible)", shows the used percentage and warns under 10 % free. Network rates read each adapter separately, ignore the spike when an adapter or VPN appears, steady the numbers, show "Sin red" offline and draw a steadier sparkline.
- Battery and storage tiles refresh every 10 and 15 seconds, and CPU, memory, battery and network readings pause while the dock is hidden, the session is locked or the computer is suspended.
- The recycle bin is read in the background every 15 to 20 seconds and right after emptying. The tile says "VACÍA" or "12 ELEM."; the panel updates while open, says "1 elemento", disables "Vaciar (12)…" when empty or unreadable, and emptying runs off the interface thread, with a neutral note on cancel.
- Sound: the tile shows the default output's level in four steps or a muted speaker with "Silencio", read-only every 5 seconds. The panel no longer rebuilds when muting or switching outputs, so keyboard focus stays put; it opens on the volume slider, lists playing applications first with idle ones folded into "N en espera", names applications by product name, updates per-application mute at once, comes back by itself when a disconnected output returns, and coalesces slider drags.
- Weather: the tile shows the chosen city while the first reading is pending, a glyph for the sky and day or night, dims readings older than 30 minutes and describes the full reading and its time. A failed fetch is retried after 2 minutes, backing off to the usual 15, and again after unlocking. In the panel, Enter searches, "Ciudad, país" filters by country and the city box is focused when no city is set.
- Music: the tile and its pause button share one surface within the widget's catalog width; the button's name follows the playback state and the tile's name includes the title. Without an artist the app's name is shown. A refused command shows a short note on the tile and panel, track changes fade the title and artwork, long titles take two lines in the panel, and "Windows no ha facilitado la sesión" is told apart from "no session".

#### Productivity and calendar
- Timer: a notification says when the time is up (quiet hours silence both) and opening the panel clears "Listo". The panel opens on Iniciar, says when a running timer ends, offers "Continuar" after a pause and pulses once when time runs out; favorites read "5 minutos", can be removed and can start on tap. The tile shows "EN PAUSA" and "TERMINADO"; after a restart a finished timer shows its configured duration instead of 00:00.
- Stopwatch: laps show their own time with the running total below, mark the fastest and slowest (from three laps) and stop at 99. Reiniciar is disabled at zero and a reset can be undone until the stopwatch starts again. The tile shows "EN MARCHA" or "EN PAUSA", and the stopwatch runs on the app's injected clock.
- Focus: the end-of-phase notification says what comes next and whether it waits for you. The tile shows the round ("FOCO 2/4"), "DESCANSO" and "EN PAUSA"; the panel shows "Ronda 2 de 4", colors breaks differently, adds "Saltar fase", asks before "Reiniciar ciclo" discards progress and keeps the phase when durations change. The progress is a thin ring that follows the seconds without motion and eases only when the phase changes. Opening the panel no longer advances a finished phase.
- Tasks: the panel opens on a one-line quick-add box (Enter adds and keeps the box ready), with reminder fields under "Recordatorio". Rows are lighter, with an edit button and a "…" menu (also on right-click) to snooze 15 minutes, 1 hour or until tomorrow at 9:00, remove the reminder or archive. Overdue reminders read "Vencida · 2 h", archiving offers "Deshacer" and archived tasks can be deleted with an undo. Editing only a task's text keeps its reminder exactly. More than two reminders due at once arrive as one notification. The tile counts completed of current tasks ("0/1"); its caption shows "1 VENCIDA" for overdue reminders, "AL DÍA" when every task is done or the time of today's next reminder, and "TAREAS" otherwise. It refreshes on changes instead of every second.
- Notes: edits are saved after a short pause and always when the panel closes, another page opens or Brisa exits, instead of on every keystroke. "+ Nueva" reuses an empty note, empty notes are dropped on leaving, the picker shows when each note changed, a search box appears with more than 8 notes and a counter near the 10,000-character limit. Archiving offers "Deshacer"; archived notes can be deleted for good after a confirmation.
- Calendar: opening it starts on today; selecting a day or changing month updates in place so focus and scroll stay put, and the month's events are read once. The grid is one keyboard stop (arrows by day and week, Page Up/Down by month, Home/End by week) and each day's name includes "hoy", "seleccionado" and its event count. Event cards open the editor when tapped and keep other actions in one "⋯" menu; times read "09:00 – 10:00", follow the 12-hour setting and mark events in progress. Archiving an event or skipping an occurrence offers "Deshacer". Importing an .ics file lists the events it will replace first and offers "Deshacer importación".
- Calendar reminders no longer fire for events already under way: a timed event is announced from 15 minutes before its start until 2 minutes after it (also after quiet hours or sleep), and the notification says when it starts; an all-day event is announced once, on its first day from 9:00.
- Clock, date, day number and day, month and year progress describe the day to screen readers and say they open the calendar; the date and day number refresh every 15 seconds and fade in once at midnight. The progress bars move only when the shown percentage changes, use a decimal comma, and the caption shows the time left ("QUEDAN 16 H"), with the exact remainder in the description.
- World time shows the place and "MAÑANA" or "AYER" when the date there differs; a zone missing on this computer reads "Zona no disponible". The panel adds "Mi zona horaria" and "UTC" shortcuts and a searchable zone list, and the tile updates at once after a choice.

### Maintenance
- Shared building blocks for widgets (`MeterRing`, `MeterMotion`, `TileDescription`, `ByteFormat`, `ClockFormat`, `TileTextFit`, `DockTileMotion`, `IDockWork.RefreshWidget`, per-widget tick intervals, initial panel focus, `LivePageLayout.FollowHeight`) are documented in `docs/WIDGETS.md`, with the motion, accessibility, undo and reminder rules.

## [0.18.0] - 2026-11-28

### Changed
- Shrink the isolated package from about 251 MiB to about 186 MiB (659 to 468 files) by publishing the Claude Code quota bridge as one trimmed self-contained executable of about 13 MiB, without changing its cache format.
- Do less work while the dock is hidden, the session is locked or the computer is suspended: tile refreshes pause, while reminders and timers keep running. No quota refresh task is queued when no quota tile is active.
- Keep keyboard focus and list position in the task panel when tasks are added, completed, archived, filtered or searched, and when returning from the task editor. The media tile keeps its artwork in place between updates, and quota, weather and health panels update in place during routine refreshes.
- Update media from the current session's property and playback events, keeping a 10-second check for new sessions instead of polling every 2 seconds. The sound panel still reads volumes every 2 seconds, only while it is visible.
- Refresh the running-application list from Windows window events, with a periodic check as a fallback.
- Preserve quota history and the weather reading after rolling back to an older version and updating again: the two caches are merged instead of the older cache file replacing the newer data.
- Keep running after a recoverable unhandled UI exception, sharing the existing failure limit with UI actions; when the limit is reached, save pending settings before exiting.
- Isolate tile build and refresh failures so a failing widget does not interrupt the other tiles.
- Coalesce settings writes while preserving the existing file format and synchronous recovery checkpoints; keep replaceable weather and quota history in a separate cache file that stays compatible with rollback.
- Include per-widget refresh timings in local health diagnostics.

### Maintenance
- Declare widget descriptors in one Core file per domain and bind their factories in one WinUI module per domain behind narrow dock capability interfaces, with one composition point and no conditional compilation. Adding a widget touches a descriptor, a class, one registration line and its text resources.
- Mark features that must outlive tiles as resident and create all others on first use.
- Read time through an injected `TimeProvider` in Core, Windows access and WinUI features, so time-dependent rules can be tested with a fixed clock.
- Report Core failures as codes and typed values, with Spanish text resolved in the UI layer, and take the remaining hard-coded colors from the dock palette tokens. User-visible text and colors are unchanged.
- Split the large test classes into one case per test grouped by topic, run them with xUnit through `dotnet test`, and pin the shipped widget order. Split deployment checks into independent scenarios.
- Pin C# formatting, record test results and coverage in Windows CI, and attach provenance attestations when the release workflow runs.

## [0.17.7] - 2026-11-19

### Fixed
- Dismiss dock panels when focus moves outside, without bringing the dock in front of the application the user clicked.
- Preserve panels while choosing files or folders and return to the panel after the owned picker closes.
- Cancel stale content layout work when dismissing a panel, while keeping Escape and explicit close keyboard focus behavior.

## [0.17.6] - 2026-11-19

### Changed
- Publish the source and releases for public downloads and fork-based contributions.
- Require pull requests and successful Windows verification on main and develop, including administrator changes.
- Retrieve update metadata and packages through anonymous HTTPS without GitHub CLI, accounts or tokens.
- Report unavailable releases and temporary GitHub rate limits clearly.
- Bind newly prepared release metadata to the exact stable source commit.

## [0.17.5] - 2026-11-18

First personal GitHub release. Earlier versions below were local development candidates.

### Added
- Ship the existing customizable dock, shortcuts, current widgets, multi-monitor preferences, account usage integrations and local recovery as a reviewed initial source snapshot.
- Check the fixed GitHub repository for stable releases at most once a day, notify about newer versions, and download a verified package for review before updating.
- Support private release access through the existing GitHub CLI session without reading or persisting its token in Brisa.
- Add headless installer layout/busy-state checks and remote-update corruption, metadata and version tests.

### Fixed
- Navigate upward to the last tray command when no command is focused.
- Keep setup progress visible when Windows reduces animations and use system text colors for errors in high contrast.

## [0.17.4] - 2026-11-18

Local candidate; no remote Release has been published.

### Fixed
- Anchor the notification-area quick menu to the Shell icon's screen rectangle and monitor, independently of the dock's monitor or DPI.
- Preserve keyboard access and dismiss the quick menu on Escape or focus loss.

### Changed
- Redesign setup with Brisa branding, rounded cards and controls, a clearer destination/options layout and installation status feedback.
- Add safe setup previews and an isolated cross-monitor tray placement check.

## [0.17.3] - 2026-11-18

Local candidate; no remote Release has been published.

### Changed
- Apply the approved dock-and-three-modules icon to the application, notification area and setup executable.
- Export eleven transparent Windows icon frames from 16 to 256 pixels and include the runtime icon in regular builds as well as published packages.

## [0.17.2] - 2026-11-18

Local candidate; no remote Release has been published.

### Fixed
- Round shortcut-list hover and selection surfaces, inset nested controls and give unpin actions more edge spacing.
- Keep drag handles compact and centered, with row height measured from content rather than a fixed estimate.

## [0.17.1] - 2026-11-18

Local candidate; no remote Release has been published.

### Changed
- Group Core and WinUI code by domain and feature, with a solution file for navigation.
- Move all operational scripts out of the root and use English file names, developer diagnostics and repository documentation.
- Put distributable maintenance scripts under `maintenance/`, with an English installer launcher.
- Separate the personal installation (`local/app`) from generated builds and release assets (`artifacts`).
- Remove unused template pages and unverified architecture profiles; archive legacy local builds outside the repository.
- Align build, setup, update, rollback, uninstall and verification paths with the new layout.

## [0.17.0] - 2026-11-18

Previous local preparation candidate; not a published GitHub Release.

### Added
- Development, contribution, security and licensing documentation, with sample-data screenshots.
- Project skills for development, verification and release preparation.
- Publication audits, isolated builds and verified packages.
- CI and manually triggered draft Releases with curated notes.
- Per-user installer with an embedded validated package.

## [0.16.6] - 2026-11-18

Local baseline; not presented as an existing GitHub Release.

### Fixed
- Label stale quota readings after transient failures and discard them after authorization rejection or account changes.
- Respect complete server retry delays.
- Bound Codex diagnostics and stabilize CPU sampling across closely spaced requests.
- Avoid identical settings writes and reject backups with duplicate fields.

### Verified
- Logic, update and recovery checks in isolation.
- Extended sample-data endurance run; this does not substitute for physical or continuous real-provider verification.
