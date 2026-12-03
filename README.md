# Proton VPN desktop widget

A standalone, unofficial Windows 11 floating widget. No administrator access,
SDK, package downloads, or account configuration required. Uses Windows WPF and
.NET Framework 4.x, including on Windows ARM64 through Windows compatibility.

## Run

Double-click **Start Widget.cmd**. The first launch compiles the source into
`bin\ProtonVpnWidget.exe`. Windows script-execution policy may require you to
build from an approved PowerShell session instead:

```powershell
.\Build.ps1
.\bin\ProtonVpnWidget.exe
```

Sign in **inside the official Proton VPN app**, not the widget. Keep Proton on its
Home screen. Drag the widget's title area to move it. The pin icon toggles
always-on-top; **–** minimizes the widget to the taskbar (polling pauses while
minimized and resumes on restore); **X** exits only the widget, leaving the VPN
unchanged. Hover the status text to see when it was last checked. The widget does not change
startup settings or save its position. To launch at sign-in, manually place a
shortcut to the built executable in your Windows Startup folder.

## Status and controls

- Refreshes every two seconds on a background worker.
- **Connected / Disconnected / Connecting** reflect Proton's own connection
  controls, not whether its process happens to be running.
- **Connect / Disconnect** invokes only the corresponding accessibility button.
  Connect uses your default connection configured in Proton. No separate VPN
  tunnel, service restart, adapter disable, or process termination is used.
- **Open Proton** restores or launches the official app.
- If Proton's Home controls are inaccessible (for example, the app is hidden in
  the tray, minimized, showing Settings, signed out, blocked by a dialog, or
  updated with different control identifiers), status may be unavailable.
  **Show controls** opens Proton; select Home, then use Connect / Disconnect.
- When Home is inaccessible but a specifically Proton-labelled adapter is up,
  **Tunnel active** is shown instead. This is explicitly weaker evidence than
  app-reported connection status; it does not verify internet access, routing,
  DNS, kill-switch state, or protection of every application. **Tunnel inactive**
  means Proton-labelled adapters exist but none is up; this is also only an
  adapter observation, not an app-reported state. Connect / Disconnect restores
  the app when needed and requires the actual corresponding Home control to
  become accessible. It refuses to act if the app disagrees with adapter status.
- Conflicting or disabled controls are not treated as a confirmed app status.
  Actions recheck the expected state before invoking and never retry a toggle
  automatically. A requested change must be confirmed by app status within
  60 seconds or the widget displays a warning.
- Windows can restrict cross-process accessibility. Run both apps as the same
  ordinary user; do not elevate the widget.

This is a floating desktop utility, **not** a Windows Widgets-board extension.
Proton currently has no connect/disconnect Windows launcher arguments, so this
integration depends on its accessibility IDs and may need updating after app changes.

## Privacy

The project contains no personal Proton information. It does not read Proton
settings, account files, credentials, tokens, logs, server lists, connection
history, IP addresses, or accessible text/value fields. It reads only:

1. Proton client process IDs/window handles to locate its window.
2. Three fixed accessibility button IDs, control types, visibility and enabled state.
3. Network-adapter names/descriptions and operational state for the explicitly
   labelled tunnel-status fallback.
4. Standard Program Files paths to locate Proton's launcher.

All observations stay in memory. There is no telemetry, HTTP request, account
input, persisted connection data, screenshot capture, or logging. Errors shown
by the widget are fixed messages, not raw exception details. Proton itself
continues to manage its existing account and connection information.

## Icon

The taskbar and shortcut icon is a distinctive VPN shield from Mihata, distributed
under its CC0-equivalent royalty-free terms. The original source and license
details are recorded in [assets/ICON-LICENSE.md](assets/ICON-LICENSE.md). It is
not a Proton VPN logo or trademark.

## Build and tests

```powershell
.\Build.ps1 -Test
```

Uses the compiler shipped with Windows .NET Framework. Tests open a synthetic
VPN window and exercise real Windows accessibility invocation: connect,
connecting, disconnect, stale-state rejection, and ambiguous, disabled, or missing
controls. They **never connect or disconnect the real VPN**. Run in an interactive
Windows desktop session.

Manually verified against the official Proton VPN Windows app v5.1.9: live
Connected / Connecting / Disconnected status (including while Proton is minimized),
a full Disconnect → Connect cycle from the widget, and **Open Proton** restoring a
minimized window. If a future Proton update renames its connection-card controls,
status will fall back to "Status unavailable" / adapter-only rather than misreport.

Upstream integration references:
[launcher](https://github.com/ProtonVPN/win-app/blob/master/src/ProtonVPN.Launcher/Program.cs),
[startup arguments](https://github.com/ProtonVPN/win-app/blob/master/src/Client/ProtonVPN.Client/Services/Bootstrapping/Bootstrapper.cs),
[connection controls](https://github.com/ProtonVPN/win-app/blob/master/src/Client/ProtonVPN.Client/UI/Main/Home/Card/ConnectionCardComponentView.xaml).
No Proton implementation code or branding assets are bundled.
