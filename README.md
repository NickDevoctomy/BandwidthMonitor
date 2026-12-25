# Bandwidth Monitor

A Windows service that runs an Ookla speed test on a schedule and sends the download and upload speeds to Home
Assistant, with a tray app that shows the latest result, starts and stops the service, and edits its settings.

## Features

- Runs `speedtest --format=json` every 30 minutes (configurable) and once when the service starts.
- Sets two Home Assistant `input_number` entities through the REST API (`input_number.set_value`).
- Keeps running without anyone signed in; restarts itself after a crash.
- Tray icon:
  - Menu shows the last test time, download and upload speeds, what the service is doing, and whether Home Assistant
    is getting the results.
  - **Run Test Now**, **Start Service**, **Stop Service**, **Settings...**, **Open Log**, **Exit** (closes the tray app
    only; the service keeps running).
  - Double-click opens **Settings**.
  - Tooltip shows the last test time, or "Running speed test..." during a test.
  - The icon turns to a warning while the service is not running or the last test failed; a failed test pops up a
    short notification. The menu and the notification only say that something failed: the error itself is in the
    service log (**Open Log**).
- Settings has two tabs, **Speed test** and **Home Assistant**. The tray app follows the Windows light or dark mode.
- The Home Assistant token is kept in Windows Credential Manager, never in a file.
- **Test** in Settings checks the Home Assistant URL, token and both entities: it reads each entity's value and sets
  it to that same value, so nothing changes. It uses the values in the dialog (saved or not), and the typed token or
  else the saved one, and works while the service is stopped. The result shows under the entities; failures are also
  in the tray log.

## Requirements

- Windows 10 or 11, x64.
- The [Ookla Speedtest CLI](https://www.speedtest.net/apps/cli).
- To build: the .NET SDK pinned in `global.json` (10.0.100 or a later feature band).

## Install

1. Build the installer (below), or take `artifacts/installer/BandwidthMonitor-<version>-x64.msi`.
2. Run the MSI. It asks for elevation, installs to `C:\Program Files\Bandwidth Monitor`, installs and starts the
   service, and adds the tray app to the all-users Startup folder and the Start menu.
3. In the tray icon's **Settings...** (or double-click the icon):
   - On the **Speed test** tab, set **Speedtest program** to the full path of `speedtest.exe` (see "Service account" below).
   - On the **Home Assistant** tab, enter the **URL**, **Access token** and the two entities.
   - Click **Test** to check them before saving (see below).
4. Coming from the PowerShell script: delete `BandwidthMonitor.lnk` from your Startup folder
   (`shell:startup`), or the script will run alongside the service.

Uninstall from **Settings > Apps**. Settings and logs in `C:\ProgramData\BandwidthMonitor` are kept; the token stays
in Credential Manager until cleared in Settings.

## Configuration

Settings are changed in the tray app's **Settings...** while the service is running. They are stored in
`C:\ProgramData\BandwidthMonitor\settings.json` and apply at once; a new interval re-times the next test from the
last one.

| Setting | Default | Meaning |
|---|---|---|
| `IntervalMinutes` | `30` | Time between tests, 1 to 1440 minutes. |
| `RunOnStart` | `true` | Run a test as soon as the service starts. |
| `SpeedtestPath` | `speedtest` | The speedtest CLI: a full path, or a name on the machine PATH. |
| `AcceptSpeedtestLicense` | `true` | Pass `--accept-license --accept-gdpr`. Needed: the service account has never accepted Ookla's terms. |
| `SpeedtestTimeoutSeconds` | `180` | Stop a test that runs longer, 30 to 900 seconds. |
| `HomeAssistantUrl` | empty | Base URL, for example `http://homeassistant.local:8123`. Empty turns updates off. |
| `DownloadEntityId` | `""` | Entity that receives the download speed, e.g. `input_number.download_mbps`. Required when `HomeAssistantUrl` is set. |
| `UploadEntityId` | `""` | Entity that receives the upload speed, e.g. `input_number.upload_mbps`. Required when `HomeAssistantUrl` is set. |

Speeds are megabits per second (10^6 bits), as speedtest.net reports them, to two decimals.

### Home Assistant token

- Enter it in **Settings > Home Assistant > Access token** and click **OK**. It is saved in your Credential Manager straight away,
  so it can be set before the service is started.
- The tray app passes it to the service over the local control pipe; the service keeps its own copy in
  LocalSystem's Credential Manager, so it works after a reboot before anyone signs in.
- The tray app sends it again each time the service starts.
- **Clear** removes both copies; it needs the service running.
- Credential name: `BandwidthMonitor:HomeAssistantToken`.

### Service account

The service runs as LocalSystem. It does not see your user PATH, so a speedtest installed with winget
(`%LocalAppData%\Microsoft\WinGet\...`) must be given by full path.

### Who can do what

| Action | Who |
|---|---|
| See status, run a test | Any signed-in user. |
| Start and stop the service | Any signed-in user (the installer grants this). |
| Change settings and the token | Members of the local Administrators group, elevated or not. The service runs the configured program as LocalSystem, so this is limited to administrators. |

## Files

| Path | What |
|---|---|
| `C:\Program Files\Bandwidth Monitor\` | `BandwidthMonitor.Service.exe` (service) and `BandwidthMonitor.exe` (tray app). |
| `C:\ProgramData\BandwidthMonitor\settings.json` | Settings. No secrets. |
| `C:\ProgramData\BandwidthMonitor\state.json` | The last successful result, shown after a restart. |
| `C:\ProgramData\BandwidthMonitor\Logs\service-<date>.log` | Service log, kept 14 days. **Open Log** opens the newest. |
| `%LocalAppData%\BandwidthMonitor\Logs\tray-<date>.log` | Tray app log, kept 7 days. |

## Build, test and run

```powershell
dotnet build BandwidthMonitor.slnx
dotnet test BandwidthMonitor.slnx
```

### Build the installer

```powershell
.\scripts\build-installer.ps1
# -> publish/win-x64/BandwidthMonitor.Service.exe and BandwidthMonitor.exe (self-contained, single-file)
# -> artifacts/installer/BandwidthMonitor-<version>-x64.msi
```

Each step's full output is in `artifacts/logs`.

### App icon

- `src/BandwidthMonitor/Assets/BandwidthMonitor.svg` is the source. `BandwidthMonitor.ico` beside it is built from
  it and committed, so builds don't need any image tools.
- The `.ico` is the tray exe's icon, the Settings window's icon, and the MSI's shortcut and Add/Remove Programs icon.
  The notification-area icon is separate: the system information and warning icons, to show the service's state.
- After changing the SVG, rebuild the `.ico` (needs ImageMagick 7, `magick.exe`, on PATH):

```powershell
.\scripts\build-icon.ps1
```

### Version numbers

- Every assembly, both exes and the MSI share one version: `VersionPrefix.<revision>`, e.g. `1.1.0.18604`.
- The revision is what a `1.1.0.*` wildcard gives: seconds since local midnight divided by two. It is worked out
  once per build (`dotnet build`, `dotnet test` without `--no-build`, `dotnet publish`) and stamped on every
  assembly, so they all match. IDE design-time builds keep the last number.
- `build-installer.ps1` gives the same number to both exes and the MSI. `-Revision <n>` uses a given number instead
  (CI passes its run number).
- The MSI's version is read from the tray exe. Each new MSI upgrades over the installed one, whatever the revision.
- To change the first three parts, set `VersionPrefix` in `Directory.Build.props`.

## How it works

- **Service** (`BandwidthMonitor.Service.exe`): a .NET worker hosted as a Windows service. `MonitorScheduler` waits
  for the next due time, a "run now" request or a settings change; `TestCycle` runs the CLI, records the result and
  calls Home Assistant.
- **Control pipe** (`\\.\pipe\BandwidthMonitor.Control`): one JSON request and one JSON response per connection.
  Commands: `Status`, `RunNow`, `GetSettings`, `SaveSettings`, `SetToken`. Network clients are refused; the caller is
  identified to decide who may change settings.
- **Tray app** (`BandwidthMonitor.exe`): polls the service every 3 seconds, starts and stops it through the service
  controller, and talks to it over the pipe. While the service is stopped, Settings shows `settings.json` read-only.

## Project layout

- `src/BandwidthMonitor.Core` (`net10.0`): all behaviour, with no Windows APIs: settings, scheduling, speed test
  parsing, Home Assistant, the control protocol and token sync. `Native/` holds the interfaces for what the OS provides.
- `src/BandwidthMonitor.Interop` (`net10.0-windows`): thin adapters over Credential Manager, processes, named pipes,
  the service controller and the shell.
- `src/BandwidthMonitor.Service`: the service's composition root.
- `src/BandwidthMonitor` (WPF): the tray app: composition root, view models, the Settings window and the tray icon.
  `Assets/` holds the app icon.
- `tests/BandwidthMonitor.Core.UnitTests`, `tests/BandwidthMonitor.UnitTests`: unit tests; `tests/Shared/` holds test
  doubles compiled into both.
- `installer/`: the WiX MSI. `scripts/build-installer.ps1` builds it.
- `scripts/build-icon.ps1`: builds the app icon from its SVG.

### Test coverage policy

`dotnet test` fails below 100 % line, branch and method coverage (`tests/Directory.Build.props`). Reports go to
`artifacts/coverage/<project>/coverage.cobertura.xml`. Code that only forwards to the OS or WPF is marked
`[ExcludeFromCodeCoverage]` with a justification.

## License

MIT. See [LICENSE.md](LICENSE.md). The Ookla Speedtest CLI is not included and has its own terms.
