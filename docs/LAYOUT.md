# Repository layout

## Maintained files

`Brisa.slnx` groups the application, the Core, Usage and Windows libraries, the bridge, the setup tool, the tests and the check projects. The root contains solution/build configuration, licensing and community documents, with no operational PowerShell scripts.

```text
src/
  Brisa.Core/
    Applications/ Configuration/ Deployment/ Dock/ Failures/
    Infrastructure/ Productivity/ Strings/ System/ Usage/ Widgets/
  Brisa.Usage/
  Brisa.Windows/
  Brisa.WinUI/
    App.xaml, MainWindow.xaml
    Assets/ Properties/
    Diagnostics/ Dock/ Features/ Platform/ UI/
  Brisa.Bridge/
tools/Brisa.Setup/
scripts/
  Build-Brisa.ps1, Start-Brisa.ps1
  Prepare-Package.ps1, New-ReleasePackage.ps1
  Get-ReleaseNotes.ps1, Test-Repository.ps1
  deployment/
    Common.ps1, Invoke-Maintenance.ps1
    Install-Brisa.ps1, Update-Brisa.ps1
    Restore-Brisa.ps1, Uninstall-Brisa.ps1
tests/
  Brisa.Tests/, Brisa.Checks/, Brisa.MediaProbe/
  Update.Checks.ps1, Deployment.Checks.ps1, Distribution.Checks.ps1
docs/
```

WinUI features have dedicated folders for Calendar, Notes, Tasks, Sessions, Productivity, Weather, Media, Sound, SystemMetrics, LocalUtilities and Usage, alongside Applications, Appearance, Maintenance and Settings. Shared UI (including `Ui`, `QuotaMeter`, `MeterRing`, `TileDescription`, `LivePageLayout` and the tile helpers) belongs in `UI`, native adapters in `Platform`, and dock interaction in `Dock`. A widget's implementation belongs to its feature; its descriptor lives in the domain file under `src/Brisa.Core/Widgets` and its factory in the domain's `*Module.cs` (for example `Features/Calendar/CalendarModule.cs`). Appearance, Maintenance, Settings and dock-integrated apps and groups still use host partials. These boundaries do not rename persisted identifiers.

Core folders group related pure models and services, including settings persistence under `Configuration` and quota models and parsing under `Usage`. They retain the `Brisa.Core` namespace. The application uses `Brisa.WinUI`; the executable name remains `BrisaDock.exe`. System feature files follow their owning class names; quota panel rendering lives in the `UsageService.Views.cs` partial. The CsWin32 generator input is `Platform/NativeMethods.txt`; existing handwritten bindings are still present. `tests/Brisa.Tests` runs logic tests; `tests/Brisa.Checks` holds subprocess fixtures and opt-in probes. See the [widget guide](WIDGETS.md) before changing lifecycle or cadence.

## Generated and private directories

| Path | Purpose | May contain user data? |
| --- | --- | --- |
| `artifacts/build/` | Default isolated build and prepared package | Only when deliberately running sample review fixtures |
| `artifacts/release-build-*/` | Fresh build used to create a candidate | No personal data allowed |
| `artifacts/releases/<version>/` | Installer, ZIP, release notes and checksums | No |
| `local/app/` | Optional personal installation | Yes: `data/` and `recovery/` |
| `qa/` | Local test results and isolated install fixtures | Possibly; never publish wholesale |
| `**/bin/`, `**/obj/` | SDK build intermediates | Do not publish |

All these paths are ignored by Git and rejected by the publication audit. Never compile over `local/app` or package it. A personal installation may retain legacy maintenance file names until it is upgraded; those are installed-version files, not maintained source.

Legacy prototypes and historical evidence were archived outside the repository during local cleanup. The current checkout does not depend on that archive. Future cleanup may remove generated files after review; user data and recovery records are not disposable build output.

## Package layout

A release ZIP contains `BrisaDock.exe`, its runtimes/assets, `Install-Brisa.cmd`, `brisa-package.json`, notices and `maintenance/`. The latter contains the six English-named deployment scripts copied from `scripts/deployment/`.

Run the root CMD launcher or pass the package root explicitly to `maintenance/Install-Brisa.ps1`. Updates, rollback and uninstall resolve their installation root as the parent of `maintenance/`. Keep packaging, setup, the WinUI maintenance launcher and their checks aligned whenever this layout changes.
