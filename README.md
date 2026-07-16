# Balagbag City FPS Optimizer v2.2

Standalone Windows utility for safer FiveM smoothing on low-end PCs. It does not modify any FiveM server/city files and does not inject into GTA V.

## Features

- Smooth and Balanced presets
- Potato preset for 4–8 GB RAM and integrated-graphics laptops
- Safe cleanup of FiveM `cache`, `server-cache`, `server-cache-priv`, and `nui-storage`
- Automatic FiveM detection and High process priority while the optimizer stays open
- Saves the current Windows power plan before switching to High Performance
- One-click restore
- CPU, RAM, charging-state, and visible background-app diagnostics
- RAM-based GTA V/FiveM graphics recommendations
- Embedded Balagbag City logo in the application header
- Premium borderless red/black dashboard
- Live CPU and RAM meters with 60-second activity graph
- Live FiveM detection and honest System Readiness score
- Preset selector, quick-action toggles, and custom window controls
- Functional Boost Center, Settings, and Tools navigation
- Separate Desktop PC and Laptop settings
- Charger warning and optional power-plan restore on exit
- Cache-size scanner, FiveM data-folder shortcut, Task Manager shortcut, and copyable diagnostics
- FiveM session timer and live game memory usage
- Low-RAM and low-disk-space warnings
- Launch FiveM and open GTA settings shortcuts
- Smart cache cleanup showing reclaimed space
- About panel and “Developed by Yielziey” branding

## Build locally

Install the .NET 8 SDK on Windows, then run:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

The EXE will be under `bin\Release\net8.0-windows\win-x64\publish`.

## Important

Close FiveM before cleaning cache. The first launch after cleanup can be slower because FiveM must rebuild and redownload disposable cache data. This tool cannot fix server-side script lag, oversized textures, thermal throttling, or insufficient hardware.
