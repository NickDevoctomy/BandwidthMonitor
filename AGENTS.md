# AGENTS.md

Instructions for AI coding agents working on Bandwidth Monitor.

## Rules

1. **Never run git commands in this repository.** Not even read-only ones. Version control here is the
   maintainer's alone: they review, commit and push.
   - The same applies to `gh` and any other tool that talks to GitHub.
   - To delete or move files, use plain file operations.
   - If a step seems to need git, stop and ask.
2. **The Home Assistant token lives in Windows Credential Manager only.**
   - The maintainer enters it in the tray app's settings, and can do so before the service is started.
   - Never write the token to `settings.json`, any other file, or the command line, and never import it from
     environment variables.
3. **No AI attribution.** Never add `Co-Authored-By`, "Generated with…" or similar lines to files, commits or PRs.
4. **Never publish anything.**
   - Don't create tags or GitHub releases, upload builds, or push packages.
   - `dotnet publish` to the local `publish/` folder and building the MSI are build steps and are fine.
5. **Leave the maintainer's machine as you found it.** Installing or running Bandwidth Monitor changes real state
   outside the repository; see "Running the app".
6. If an action is blocked or fails, stop and report it. Don't substitute a different or more destructive action.
7. **Report honestly how things were checked.**
   - Say exactly what was run: which suites, which configuration.
   - Say what was skipped, and why. In particular, say whether a change was seen working in the installed service and
     tray app or only in unit tests.
   - A pass with rules or tests switched off is not a pass.
   - If something failed and you could not find out why, say so.
8. **A question or an instruction for the maintainer always comes last.** Never ask a question, or give steps for them
   to follow, and then carry on with tool calls: their output pushes it off screen.

## Project

Bandwidth Monitor runs an Ookla speed test on a schedule and sends the download and upload speeds to Home Assistant.
It replaces `BandwidthMonitor.ps1` (kept in the repository for reference) and keeps every feature it had. The README
covers the features, settings and architecture.

It is a .NET 10 Windows service plus a WPF tray app (`global.json`), installed by a WiX MSI.

Layout:

- `src/BandwidthMonitor.Core` (`net10.0`): all behaviour, with no Windows APIs.
  - `Settings/`: `MonitorSettings`, the settings file and live settings.
  - `SpeedTest/`: runs the CLI and parses its JSON lines.
  - `HomeAssistant/`: the `input_number.set_value` calls.
  - `Monitoring/`: the scheduler, one test cycle, the last result and the live status.
  - `Control/`: the control pipe protocol, its server and client, and token sync.
  - `Hosting/`: `IServiceModule`, `IStartable`, the single-instance guard, and the two Core modules
    (`MonitoringServiceModule` for the service, `ClientServiceModule` for the tray app).
  - `Native/`: the interfaces for everything the OS provides.
- `src/BandwidthMonitor.Interop` (`net10.0-windows`): thin adapters over Credential Manager, processes, named pipes,
  the service controller and the shell.
- `src/BandwidthMonitor.Service`: the service's composition root (`Program.cs`).
- `src/BandwidthMonitor` (WPF): the tray app's composition root (`App.xaml.cs`), view models, the Settings window and
  the tray icon.
  - `Assets/BandwidthMonitor.svg` is the app icon's source. `scripts/build-icon.ps1` (ImageMagick 7) builds
    `BandwidthMonitor.ico` from it, the only way to make the `.ico`; commit both. The exe, the Settings window and the
    MSI all use that one `.ico`.
- `tests/BandwidthMonitor.Core.UnitTests` and `tests/BandwidthMonitor.UnitTests`: unit tests. `tests/Shared/` holds
  test doubles compiled into both.
- `installer/`: the WiX MSI (not in the solution). `scripts/build-installer.ps1` publishes both exes and builds it.
- `.github/workflows/ci.yml`: builds, tests and builds the installer on Windows.

## Design rules

- **Dependency injection throughout.**
  - Every piece of behaviour is an injectable class behind an interface.
  - Each project registers its services in an instance `IServiceModule` class, not in static `Add*` extension methods.
  - `Program.cs` (service) and `App.xaml.cs` (tray app) are the only composition roots.
  - Tray background services implement `IStartable`; `IApplicationStarter` starts them on the UI thread.
- **No static helper classes.** Private static methods inside a class are fine.
- **Core has no Windows dependencies.** New OS access gets an interface in `BandwidthMonitor.Core/Native` and an
  adapter in `BandwidthMonitor.Interop`.
  - Adapters stay thin: they call the OS and return the result. Any decision belongs in Core, where it can be tested.
  - Adapters are marked `[ExcludeFromCodeCoverage(Justification = "...")]`.
- **The service runs as LocalSystem.**
  - It doesn't see the user's PATH or Credential Manager. The token reaches it only through the `SetToken` pipe
    command, and it keeps its own copy in LocalSystem's Credential Manager.
  - The tray app sends the user's token once each time the service starts (`TokenSynchronizer`, keyed on
    `MonitorStatus.ServiceStartedAt`).
- **The control pipe is the only way into the service.**
  - Commands are the `ControlCommand` enum. One JSON request and one JSON response per connection (`ControlJson`).
  - `SaveSettings` and `SetToken` are for members of BUILTIN\Administrators only (enabled or UAC-filtered), checked
    on the caller's impersonated identity. They let the caller choose a program the service runs as LocalSystem.
  - The pipe's ACL refuses network clients.
- **Starting and stopping the service** go through the service controller, not the pipe. The MSI's service ACL lets
  interactive users start and stop it.
- **One UI thread for state in the tray app.** Timer ticks are posted through `IUiDispatcher`.
- **Use `TimeProvider` for time and timers.** Tests use `FakeTimeProvider`, or `CountingTimeProvider` (in
  `tests/Shared`) to advance time only once the code under test has created its timer.
- **MVVM.**
  - View models use CommunityToolkit.Mvvm (`[ObservableProperty]` on partial properties, `[RelayCommand]`).
  - Code-behind in `Views/` is limited to what WPF can't bind (the `PasswordBox`). Logic goes in view models.
- **Look.** The tray app uses .NET's built-in Fluent theme (`ThemeMode="System"` in `App.xaml`), which follows the Windows
  light or dark mode. Use the theme's brushes with `DynamicResource` (e.g. `SystemFillColorCriticalBrush`), never fixed
  colours, and base any style for a themed control on the theme's own.
- **Settings.**
  - Settings live in `%ProgramData%\BandwidthMonitor\settings.json`, written only by the service.
  - `MonitorSettings.Validate` and `Normalize` are the one place for ranges and clean-up.
  - A new or changed setting also goes in the README's configuration table and the Settings window.
- **Errors go in the logs, not the tray.** The tray menu and notifications only say that something failed, in a few
  words, and point to the log (e.g. "Last test failed (see log)"). The service logs the full error.
- **Speeds are megabits per second, 10^6 bits**, rounded to two decimals, as speedtest.net reports them.
- **Logging** uses source-generated `[LoggerMessage]` partial methods on the class that logs, not
  `logger.LogX(...)` calls. Never log the token.

## Build and test

Prerequisites: the .NET SDK pinned in `global.json`.

```powershell
dotnet build BandwidthMonitor.slnx
dotnet test BandwidthMonitor.slnx
.\scripts\build-installer.ps1   # publish/win-x64/*.exe and artifacts/installer/BandwidthMonitor-<version>-x64.msi
```

- **Warnings are errors.** StyleCop.Analyzers and the .NET `latest-recommended` analyzers run on every project. House
  style is in `.editorconfig` and `stylecop.json`. The MSI's validation (ICE) warnings are errors too.
  - Fix warnings; don't suppress them without the maintainer's agreement.
  - The installer's shortcuts are advertised, on the exe's own component: non-advertised shortcuts fail ICE43/ICE57.
- **Coverage must stay at 100 %** for lines, branches and methods. `dotnet test` runs coverlet and fails below that
  (`tests/Directory.Build.props`). Reports go to `artifacts/coverage/<project>/coverage.cobertura.xml`; read them to
  find the gaps.
  - Close a gap with a test, or remove code that can't be reached. Use `[ExcludeFromCodeCoverage]` only for code
    that just forwards to the OS or WPF, and always with a justification.
  - Coverlet counts `event?.Invoke` and `?.` as branches: cover the "no subscriber" and "null" cases too.
- **Unit tests:**
  - xUnit v3 and NSubstitute.
  - One test class per file, named after the class under test.
  - Name them `Given<State>_When<Action>_Then<Outcome>`.
  - Mark the parts of every test method with `// Arrange`, `// Act` and `// Assert` comments (`// Act & Assert` where
    the assert does the acting, e.g. `Assert.Throws`). Leave out `// Arrange` when there is nothing to arrange.
  - Test projects end in `.UnitTests`, and their namespaces must contain that suffix. The shared test doubles are in
    `BandwidthMonitor.UnitTests.TestDoubles`.
  - NSubstitute returns `""`, not `null`, from unconfigured string members. Configure `.Returns((string?)null)` when a
    test needs a missing value.
  - A test that waits on a background loop waits for the loop's own signal (a timer created, a call received) with
    `Eventually`, never for an earlier side effect: that races the code under test.
- **Never work around a build failure.**
  - If a build fails for a reason you don't understand, stop and show the maintainer the full error.
  - Never add a build flag, environment variable, clean-up step (deleting `bin` or `obj`) or build server shutdown to
    get past a failure.

## Running the app

Installing the MSI or running either exe touches real state on the maintainer's machine.

- **Ask before installing, uninstalling, starting or stopping the service.** It is per-machine and needs elevation.
- **`%ProgramData%\BandwidthMonitor`** holds the maintainer's `settings.json`, `state.json` and service logs.
  - Never delete or overwrite their settings. To try a setting, change only that value through the tray app, and put
    it back afterwards.
  - Read `Logs\service-*.log` there, and `%LocalAppData%\BandwidthMonitor\Logs\tray-*.log`, to check behaviour.
- **Credential Manager** holds the maintainer's real token (`BandwidthMonitor:HomeAssistantToken`, for their user and
  for LocalSystem). Never read it out, overwrite it or clear it.
- **Each speed test uses real bandwidth and sets the maintainer's real Home Assistant entities.** Don't run tests
  (or start the service) more than the change needs.
- **Only one tray app runs per user** (a named mutex). If the maintainer's copy is running, a new one exits at once.
  Don't stop their copy without asking; stop the copies you start.
- **Spikes and experiments** go in the session scratchpad, never in the repository.

## Docs

- Keep the README in step with features, settings, files and the project layout.
- **Version numbers:** every assembly, both exes and the MSI share `VersionPrefix.<revision>`.
  - The revision is the `*` wildcard's (seconds since local midnight ÷ 2), worked out once per build in
    `BandwidthMonitor.Core` by `Directory.Build.targets`, written to `artifacts\build-revision.txt` and stamped on
    every assembly. Don't use a real `*` in a project: the compiler works it out per project, so assemblies differ.
  - `-p:BuildRevision=<n>` uses a given number; `build-installer.ps1` passes one number to every step.
  - The MSI's version is bound to the tray exe's file version (`!(bind.FileVersion.TrayExe)`), and
    `AllowSameVersionUpgrades` makes every new MSI upgrade whatever the revision.
  - Don't change `VersionPrefix` in `Directory.Build.props` unless asked.
