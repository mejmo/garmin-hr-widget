<p align="center">
  <img src="docs/logo.svg" width="112" alt="Heart Rate Widget logo">
</p>

<h1 align="center">Heart Rate Widget</h1>

<p align="center">Live heart rate from your Garmin watch, always on top of your Windows desktop.</p>

<p align="center">
  <a href="../../actions/workflows/ci.yml"><img src="https://github.com/mejmo/garmin-hr-widget/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <a href="../../actions/workflows/build.yml"><img src="https://github.com/mejmo/garmin-hr-widget/actions/workflows/build.yml/badge.svg" alt="Build installer"></a>
  <a href="../../releases"><img src="https://img.shields.io/badge/download-installer-FF3D68?logo=windows&logoColor=white" alt="Download installer"></a>
  <br>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows&logoColor=white" alt="Windows 10 | 11">
  <img src="https://img.shields.io/badge/.NET-9-512BD4?logo=dotnet&logoColor=white" alt=".NET 9">
  <img src="https://img.shields.io/badge/Bluetooth-LE-0082FC?logo=bluetooth&logoColor=white" alt="Bluetooth LE">
  <img src="https://img.shields.io/badge/code%20signing-Azure-0089D6?logo=microsoftazure&logoColor=white" alt="Signed with Azure Artifact Signing">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-Apache%202.0-D22128?logo=apache&logoColor=white" alt="License: Apache 2.0"></a>
</p>

A small always-on-top Windows widget that shows your live heart rate from a Garmin watch, with a smooth scrolling
chart. It reads the watch directly over Bluetooth LE: no Garmin Connect, no cloud, no login.

<p align="center">
  <img src="docs/classic.gif" width="32%" alt="Classic design: dark glass card, red heart, live green chart">
  <img src="docs/wasteland.gif" width="32%" alt="Wasteland design: green phosphor terminal with pixel heart, scanlines and a waving pixel robot">
  <img src="docs/steampunk.gif" width="32%" alt="Steampunk design: copper frame with gears and pipes, pulsing clockwork heart and a turning gear">
  <br>
  <sub><b>Classic</b> &nbsp;·&nbsp; <b>Wasteland</b> &nbsp;·&nbsp; <b>Steampunk</b></sub>
</p>

## Install

1. Download `HeartRateWidget-Setup-x.y.z.exe` from [Releases](../../releases).
2. Run it. No admin rights needed.
3. Optional: tick **desktop shortcut** or **Start with Windows**.
4. Pick a design.
5. After installing, turn on heart-rate broadcast on the watch (see below) and click **Search for watch**.
6. Finish. The widget starts and connects to your watch.

Needs Windows 10 (2004) or 11 with Bluetooth.

## Watch setup

On a fēnix 8:

1. Hold **MENU**.
2. Open **Health & Wellness**.
3. Open **Wrist Heart Rate**.
4. Turn on **Broadcast Heart Rate**.

Other watches and chest straps that broadcast heart rate over Bluetooth work too.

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

## License

[Apache License 2.0](LICENSE) © 2026 DevelMagic s.r.o.

You may use, change and share this code, but every copy and every derived work must keep the copyright notice and
the attribution in [NOTICE](NOTICE).
