# Heart Rate Widget

A small always-on-top Windows widget that shows your live heart rate from a Garmin watch, with a smooth scrolling
chart. It reads the watch directly over Bluetooth LE: no Garmin Connect, no cloud, no login.

| Classic | Wasteland | Steampunk |
|:---:|:---:|:---:|
| <img src="docs/classic.gif" width="270" alt="Classic design: dark glass card, red heart, live green chart"> | <img src="docs/wasteland.gif" width="270" alt="Wasteland design: green phosphor terminal with pixel heart, scanlines and a waving pixel robot"> | <img src="docs/steampunk.gif" width="270" alt="Steampunk design: copper frame with gears and pipes, pulsing clockwork heart and a turning gear"> |

## Install

Download `HeartRateWidget-Setup-x.y.z.exe` from [Releases](../../releases) and run it. It installs for the current user
(no admin needed) and adds a Start menu entry, plus optional desktop and autostart shortcuts.

Requires Windows 10 (2004) or 11 with Bluetooth.

## Watch setup

Turn on **Broadcast Heart Rate** on the watch. On a fēnix 8: hold **MENU** → **Health & Wellness → Wrist Heart Rate →
Broadcast Heart Rate**. Any watch or strap that broadcasts the standard Bluetooth heart-rate service should work.

## Using it

- **Move:** drag with the left mouse button. **Transparency:** mouse wheel.
- **Close:** the × that appears on the top-left corner when you hover, or Close in the right-click menu.
- **Right-click:** design (Classic, Wasteland, Steampunk), size (Normal, Small), chart span (1 / 5 / 15 / 30 min),
  opacity, heart-rate zones (max HR), always on top, Close.
- **Status dot:** green = live data, amber = searching or connecting, red = error. It reconnects by itself.
- Close it with the × or **Close** (or Alt+F4) rather than killing the process, so the watch's Bluetooth link is
  released.

Options (remembered once set):

| Option | Meaning |
|---|---|
| `--max-hr 188` | Colour the chart and badge by heart-rate zone |
| `--name fenix` | Connect only to a device whose name contains this text |
| `--theme steampunk` | Design: `classic`, `wasteland` or `steampunk` |
| `--size small` | Size: `normal` or `small` |
| `--demo` | Simulated data, no Bluetooth (doesn't change saved settings) |

In Wasteland the little robot's chest light blinks with your heartbeat; in Steampunk the gear turns one tooth per beat.

Settings live in `%APPDATA%\HeartRateWidget\settings.json`.

## Build

```powershell
dotnet publish -c Release -r win-x64 -o publish
```

Produces a single self-contained `publish\HeartRateWidget.exe` (.NET 9 SDK needed to build, nothing to run it).

## Releases

Push a tag such as `v0.2.0`: GitHub Actions builds the app, signs the exe and the Inno Setup installer with Azure
Artifact Signing and attaches the installer to the Release. Signing needs repository secrets `AZURE_TENANT_ID`,
`AZURE_CLIENT_ID` and `AZURE_CLIENT_SECRET`; without them the build is unsigned. The signing account and certificate
profile are set in the workflow (variables `AZURE_SIGNING_ENDPOINT`, `AZURE_SIGNING_ACCOUNT`, `AZURE_SIGNING_PROFILE`
override them).
