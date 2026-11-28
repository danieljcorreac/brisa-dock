# Changelog

Changes describe their effect for users and contributors. Tagged versions come from `main`; entries marked as local candidates are not published Releases.

## [Unreleased]

### Changed
- Dock tiles give brief press feedback, and hover is consistent by tile kind: application and dock-control icons magnify by the chosen amount, while widget tiles such as search, keyboard, recycle bin and sound lift slightly instead of jumping.
- The CPU and RAM tiles show a ring with a track that eases to new whole percentages (instant with reduced motion), fit "100" inside the ring, and expose their current reading to screen readers and the tooltip.
- Progress meters no longer animate changes too small to see, and meters, rings, the focus ring and the calendar's today marker follow high-contrast colors.
- The search panel opens with the text box focused.
- Sizes and speeds use consistent units with a decimal comma, up to TB (for example "1,8 TB" instead of "1862 GB", "512 MB" instead of "0 GB"); the 12-hour clock and world time show "9:05 AM" regardless of the Windows region format, and long tile values shrink to fit.
- The battery and storage tiles refresh every 10 and 15 seconds, and CPU, memory, battery and network readings pause while the dock is hidden, the session is locked or the computer is suspended.
- System metrics: CPU shows a short moving average and "—" until the first reading instead of 0 %; CPU and memory switch to a warning color at 90 % and above; the system panel uses one layout for the processor and memory cards and the system tile describes both readings. Battery shows "Sin batería" on computers without one (and "Sin lectura" when Windows does not answer), a bolt while charging, and the saver line only when it is on. Storage is read in the background, so a sleeping disk or a dead network share no longer freezes the dock; the panel lists drives asynchronously, marks a saved drive that is missing as "(no disponible)", shows the used percentage and warns under 10 % free. Network rates no longer spike when an adapter or VPN appears, read each adapter separately, steady the numbers, show "Sin red" when offline and draw a steadier sparkline with a baseline. All of them describe their readings to screen readers and the tooltip.
- Progress bars show low values such as 3 % instead of drawing nothing below about 5 %.
- Music: the tile and its pause button share one surface within the widget's catalog width, the button's name and tooltip follow the playback state, and the tile's name includes the current title. Without an artist, the app's name is shown (with friendlier names such as "Spotify" instead of package ids). A refused or failed command shows a short note on the tile and in the panel instead of opening a message page. Track changes fade the title and artwork briefly. In the panel, long titles take at most two lines with the full title in a tooltip, the transport buttons are centered icons, the seek bar's tooltip shows the position as time, and "Windows no ha facilitado la sesión" is told apart from "no session".
- Sound: the tile shows the default output's level in four steps or a muted speaker with "Silencio", read-only every 5 seconds, and describes the volume to screen readers. The panel no longer rebuilds when muting or switching outputs, so keyboard focus stays put: the volume card shows "Silenciado" and fades its number, and only the volume and the application list change with the output. The panel opens on the volume slider, shows status messages under the output picker, lists playing applications first with idle ones folded into "N en espera", names applications by their product name (with a counter when names repeat), updates a per-application mute at once and comes back by itself when a disconnected output returns. Volume slider drags are coalesced instead of writing every step.
- Weather: the tile shows the chosen city (with "—") while the first reading is pending instead of "Elige ciudad", a glyph for the sky and day or night, dims readings older than 30 minutes, and describes the full reading and update time to screen readers and the tooltip. Temperatures no longer show "-0°". A failed fetch is retried after 2 minutes, backing off to the usual 15, and again after unlocking. In the panel, Enter searches, "Ciudad, país" filters by country, the city box is focused when no city is set, and "Desconectar ciudad" moves below the search.
- Timer: a notification says when the time is up, even with the sound off (quiet hours silence both). Opening the panel after it finished clears "Listo" from the tile, and after restarting Brisa a finished timer shows its configured duration instead of 00:00. The panel opens on Iniciar, says when a running timer ends, offers "Continuar" after a pause, disables Reiniciar when there is nothing to reset and pulses once when the time runs out. Favorites read "5 minutos", can be removed, and can optionally start on tap; the duration fields and sound sit under "Duración y sonido", and using a new duration while running keeps the timer running. The tile shows "EN PAUSA" and "TERMINADO", fits hour-long values and describes its state to screen readers.
- Stopwatch: laps show their own time first with the running total below, the fastest and slowest laps are marked (from three laps), new laps slide in and the list stops at 99. The panel opens on Iniciar, the lap button reads "Vuelta", Reiniciar is disabled at zero and a reset can be undone until the stopwatch starts again; the panel height follows the lap list. The tile shows "EN MARCHA" or "EN PAUSA" instead of a trimmed caption, fits hour-long values and describes the state to screen readers. The stopwatch now runs on the app's injected clock.
- Focus: the end-of-phase notification says what comes next ("Sesión terminada. Toca descansar 5 min", "Descanso terminado. Empieza a concentrarte (25 min)") and whether it waits for you. The tile shows the round while running ("FOCO 2/4"), "DESCANSO" and "EN PAUSA", and describes the phase to screen readers. The panel opens on its main button, shows a larger phase label with "Ronda 2 de 4", colors breaks differently from work, adds "Saltar fase", asks before "Reiniciar ciclo" discards progress, keeps the phase and completed sessions when durations change, and includes the sound switch. Opening the panel no longer advances a finished phase by itself. Phase changes fade the label and ring color and ease the ring, with one pulse when a phase ends. The focus ring is a thin ring with its own track instead of a heavy band near the end of a phase; it follows the seconds without motion and eases only when the phase changes.
- Tasks: the panel opens on a one-line quick-add box with a "+" button; Enter adds and keeps the box ready for the next task, and the reminder fields sit under "Recordatorio" (choosing a date or time turns the reminder on). Rows are lighter, with an edit button and a "…" menu (also on right-click) to snooze 15 minutes, 1 hour or until tomorrow at 9:00, remove the reminder or archive the task. Overdue reminders read "Vencida · 2 h" in the warning color, completed tasks are struck through and dim, and moved or new rows slide in briefly. Archiving offers "Deshacer", and archived tasks can now be deleted with an undo while the panel stays open. The panel height follows the list, search and filter share one row, and reminder dates and times follow the 12-hour setting. Editing only the text of a task keeps its reminder exactly, even when it was saved under another UTC offset. The tile shows "1 VENCIDA", "AL DÍA" or today's next reminder time, describes the tasks to screen readers, and refreshes on changes instead of every second. More than two reminders due at once (after sleep or a restart) arrive as one notification, and single reminders include their time.
- Notes: typing no longer saves the whole configuration on every keystroke; edits are saved after a short pause and always when the panel closes, another page opens or Brisa exits. The panel opens with the cursor at the end of the note, "+ Nueva" reuses an empty note instead of piling them up, empty notes are dropped when you leave, and switching notes swaps the text in place with a short fade. The picker shows when each note changed ("hace 2 h"), a search box appears with more than 8 notes, and a counter appears near the 10,000-character limit. Archiving offers "Deshacer", the archived view shows how many there are, and archived notes can be deleted for good after a confirmation, which frees room under the 100-note limit. Untitled notes read "Sin título", long titles end with "…" without splitting emoji, and the tile describes the notes to screen readers and only reads them when they change.
- Calendar: opening it from a tile or the shortcut starts on today. Selecting a day or changing month updates the grid and the day's events in place, so focus and scroll stay put, and the month's events are read once instead of for every cell. The grid is one keyboard stop: arrows move by day and week, Page Up/Down by month and Home/End to the start and end of the week, and each day's name includes "hoy", "seleccionado" and its number of events. Days with events show a small dot, other months' days are dimmed, the selected day uses the highlight colors and today keeps its ring when selected. The panel reads header, grid, the selected day with its event count, its events, "+ Añadir evento", pending tasks (soonest reminder first, archived ones left out) and the import and export tools. Event cards open the editor when tapped and keep their other actions in one "⋯" menu; times read "09:00 – 10:00" (with the date only when the end falls on another day), follow the 12-hour setting and mark events in progress. Archiving an event or skipping an occurrence offers "Deshacer". Importing an .ics file lists the events it will replace before anything changes and offers "Deshacer importación" while the calendar stays open. The event editor uses local dates and times consistently and its pickers follow the 12-hour setting. Changing month slides the days in the direction of travel and the day's first events slide in, both instantly with reduced motion.
- Clock, date and day number: they describe the day to screen readers and the tooltip and say that they open the calendar; the date and day number refresh every 15 seconds instead of every 2, and the face fades in once when the day changes at midnight. The clock keeps its one-second tick so the minute changes on time, without rewriting unchanged text.
- Day, month and year progress: the bar only moves when the shown percentage changes (it no longer animates every 30 seconds for the same "0,0 %"), the year shows whole percentages, values use a decimal comma, and the caption shows the time left ("QUEDAN 16 H", "QUEDAN 33 D") with the exact remainder in the description and the panel ("Faltan 16 h 23 min"). The panels use Spanish month names and write only changed text.
- World time: the tile shows the place ("TOKYO", the Windows region's own city for shared zones, such as "MADRID") and "MAÑANA" or "AYER" when the date there differs, with the offset and the difference from your time in the tooltip. A zone missing on this computer reads "Zona no disponible" instead of silently showing UTC. The panel names the place, adds "Mi zona horaria" and "UTC" shortcuts and a searchable list of zones, opens on the search box, follows the list's height and updates the tile at once after a choice.
- Claude, ChatGPT and AI limits: the three tiles describe every percentage, the next reset and whether the reading is a previous one to screen readers and the tooltip ("Claude: 5 h 67 %, Semana 92 %, casi al límite. 5 h se restablece en 2 h 10 min · hoy 18:40."). Without percentages a tile says why: "Consultando…", "Desactivado", "Pendiente de lectura" or a short reason such as "Configura el puente" or "Falta codex.exe", instead of always "Conectar mi plan". A previous reading shows its age ("Claude · hace 18 min") in a muted run that no longer pushes the name out, and a query running over a reading older than 15 minutes (or one whose window already reset) keeps it marked as previous instead of drawing it as current. Windows at 85 % or more carry a warning sign and "casi al límite" ("al límite" at 100 %), so the warning no longer relies on color. Resets read the same everywhere: "Se restablece en 2 h 10 min · hoy 18:40" or "en 3 d · jue 4 dic, 07:45". The AI limits tile shows a small meter under each number, "Conectar", "Consultando…" or the failure reason across a row instead of dashes (keeping "—" for a window a connected provider does not offer), places a Codex window of another length in its position instead of dropping it, and explains its "*" marker.
- Claude and ChatGPT panels: one quota row design (also in the AI limits panel, at a smaller scale) with hairlines between windows, a state label with a sign and a color per state ("Conectado", "Lectura anterior", "Revisar conexión"…), and the reading time as "hace 3 min · 09:14". Refreshing says "Comprobando…" and then "Recién comprobado", also when the 30-second limit skipped the query. The selected Claude source is announced as selected, choosing it again only checks it again instead of clearing the reading, and only the next required step is an accent button: "Configurar puente" when the bridge has not delivered a reading, "Elegir codex.exe…" when Codex is not found. "Conexión y opciones" opens once by itself when the connection needs attention, the panel grows with it, and the Codex options show the executable in use. After reconnecting Codex the panel says the first reading is pending instead of "Conecta tu plan". The AI limits panel shows each provider's state and says "Actualizar" or "Actualizar ambos" depending on how many are connected. Quota alerts name "ChatGPT · Codex" and include when the window resets.
- Quota history: the charts come first, drawn at the panel's width with 0/50/100 labels and a dashed line at the alert threshold; readings are one line each, ten at a time with "Mostrar más"; the alert settings sit in "Avisos de cuota" at the end (the threshold is disabled while alerts are off), and an empty history offers "Conectar".
- Claude Code bridge setup: the steps are numbered rows, "Copiar configuración" confirms with "Copiado", the page warns when the bundled bridge is missing and shows the bridge's live state with "Comprobar ahora". The direct-query consent page groups its unchanged sentences under "Qué se usa", "A dónde se envía", "Qué se guarda" and "Cómo desactivarlo".
- Applications: dragging a pinned shortcut lifts and fades it, outlines the shortcut or group under the pointer and says what releasing does ("Soltar para agrupar", "Soltar para añadir a Trabajo"); dropping on itself or on empty space does nothing. The running mark under an app is 4 px high, follows high contrast and eases between the short and wide (foreground) widths; a running-only app that closes fades out instead of vanishing. Running apps say "En ejecución" (and the number of windows) to screen readers and in the tooltip, and keyboard focus stays on the same app when the tiles are rebuilt instead of jumping to the next widget.
- Search: the panel is called "Buscar o abrir" and says under the box what Intro will do; its button reads "Abrir" for a path, web address ("www.…" or "https://…"), "shell:" location or "ms-settings:" page and "Buscar" otherwise. Paths accept %VARIABLES%, forward slashes and the quotes of "Copiar como ruta de acceso". A path that does not exist says so instead of being searched on the web, and paths are checked in the background, so a dead network share no longer freezes the dock. An empty search asks for text, and a successful one clears the box.
- On-screen keyboard: the tile now also closes the keyboard (Windows refused the previous close request), shows "ABIERTO" with an accent icon while it is open and describes what it does to screen readers and the tooltip. The search and keyboard tiles no longer refresh on a timer.
- Applications do less work: group marks work out their members' windows once per change instead of every second (and ease and follow high contrast like app marks), shortcut targets are resolved once per group when the tiles are built, each icon is decoded into one shared image, and the icon cache keeps the most recently used icons instead of emptying itself when full and retries icons that failed after five minutes instead of never. The shortcut editor counts windows from the dock's list instead of enumerating them again.
- Applications and folders page: lighter and better ordered. The visibility card says where shortcuts open, "+ Crear grupo" sits beside "MIS ACCESOS", one line explains ordering and groups, and the less frequent options are folded into "Más formas de añadir" and "Iconos y aplicaciones abiertas". Unpinning a shortcut or ungrouping a group offers "Deshacer" next to the message (focus waits on it) instead of losing the arrangement. With nothing pinned or running, the dock's add tile reads "Añadir aplicaciones". In "Añadir accesos", Intro pins the first match of the search.
- Folder quick view: hidden and system files are left out (as in Explorer), and up to 5,000 items are read and sorted (folders first, then by name) before the first 200 are shown, so large folders no longer show whatever Windows returned first. The filter waits for a short pause in typing, the list slides in once, and the panel height follows the filtered list. Recent documents give up after 5 seconds with a short message instead of waiting forever. Shortcut placeholder icons are readable in the light theme.
- Opening an address, a Windows settings page, a folder or a file that fails now says what could not be opened instead of suggesting to re-add a shortcut.
- Quota providers (Claude Desktop history and direct query, the Claude Code bridge file and Codex CLI) now run their file, decryption and process work off the interface thread, so a slow disk or Codex start no longer freezes the dock. Results are applied as before, with the same refresh limits. If the Codex executable changes while a query runs, the panel no longer stays "Consultando" forever. The direct-query HTTP client is released on exit.

### Fixed
- The recycle bin tile no longer keeps the count it read when it was built: the bin is read in the background every 15 to 20 seconds and right after emptying. The tile says "VACÍA" (with a dimmer icon) or "12 ELEM." and describes the count and size to screen readers and the tooltip ("Papelera, 12 elementos, 3,4 MB"); the caption fades briefly only when the count changes. The panel updates while open, reads "1 elemento" instead of "1 elementos", highlights "Abrir papelera", shows the count on "Vaciar (12)…" and disables it when the bin is empty or unreadable, and says so in a short line instead of an error. Emptying runs off the interface thread while Windows asks for confirmation, and cancelling leaves a neutral note.
- Closing a window from the window previews no longer hides the panel: its card fades out, the remaining cards close up, the "N ventanas" subtitle updates and focus moves to the next window; the panel closes when the last window is closed. Clicking a preview or its title also activates that window.
- Running-application tiles no longer stay stale for up to 45 seconds when a window opened or closed while a dock menu, a drag or the dock editor was open: the change is read as soon as it ends. The first running-app tiles no longer wait for the installed-application catalog, which is read afterwards. Window title changes (browsers, terminals, players) are read at most every 2 seconds instead of re-reading every window about every 150 ms; windows opening, closing or taking the foreground are still read at once.
- Calendar reminders no longer fire for events that are already under way: a timed event is announced from 15 minutes before its start until 2 minutes after it, including after quiet hours or sleep, and the notification says when it starts ("Reunión · en 15 min (14:30)"). All-day events are announced once on their first day from 9:00 ("Viaje · hoy, todo el día"), instead of at any time while they last; the editor and event cards say so.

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
