# Coolpad Efficiency

A tray-only WinForms monitor for hardware temperatures and fan speeds, built on
`LibreHardwareMonitorLib`. There is no main window: the current CPU temperature is drawn
directly onto the tray icon, and a left click opens a borderless popup listing every
selected sensor.

## Behaviour

Left-clicking the tray icon opens the popup next to the cursor, anchored to the edge of the
working area nearest the click so it lands correctly regardless of where the taskbar sits.
The popup hides when it loses focus, when Escape is pressed, or when the tray icon is
clicked again. Right-clicking the icon shows a context menu whose only entry is Exit.

Sensors are polled every two seconds on a background task. The popup always renders from
the most recent cached snapshot, so opening it never waits on a hardware read.

## Sensor selection

One representative temperature is chosen per CPU and GPU. Because vendor naming differs —
Intel reports `CPU Package` while AMD reports `Core (Tctl/Tdie)`, and Nvidia reports
`GPU Core` while AMD reports `GPU Hot Spot` — a preference list is tried first and the
hottest plausible sensor is used as a fallback. Motherboard and controller devices
contribute fan speeds only, since their SuperIO temperature channels are mostly unlabelled
dummies. Fans reading zero RPM are dropped, which removes unpopulated headers.

## Administrator rights

The library loads a kernel driver to read the LPC bus, so the application must run
elevated. This is already configured in `app.manifest`:

```xml
<requestedExecutionLevel level="requireAdministrator" uiAccess="false" />
```

The manifest is wired into the build through the `ApplicationManifest` property in
`CoolpadEfficiency.csproj`. If you create a new project from scratch, add the manifest via
*Add > New Item > Application Manifest File* and change the default `asInvoker` level to
`requireAdministrator`.

## Starting automatically at logon

An elevated application cannot be launched from the Startup folder or a `Run` registry key
without a UAC prompt on every boot. Use a scheduled task with highest privileges instead,
run once from an elevated prompt:

```bash
schtasks /create /tn "Coolpad Efficiency" /tr "\"%LOCALAPPDATA%\Programs\CoolpadEfficiency\CoolpadEfficiency.exe\"" /sc onlogon /rl highest /f
```

Adjust the path to wherever you publish the executable.

## Build and run

```bash
dotnet build -c Release
```

```bash
dotnet publish -c Release -r win-x64 --self-contained false
```

The executable must be started elevated; launching it from a non-elevated shell will raise
the UAC prompt.
