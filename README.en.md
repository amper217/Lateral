# Lateral

**A side bar for your apps and games on Windows.** It sticks to the edge of your screen, hides to a 9 px strip and slides out on hover. Free and open source (MIT).

[Español](README.md)

![Lateral in its six styles](docs/capturas/rgb.png)

## What it does

- **Add apps by dropping them on it.** An .exe, a shortcut, a Steam or Epic shortcut, a folder or any file. It lands right where you drop it, even on the hidden strip.
- **Automatic, high-resolution icons.** Taken from the program itself (256 px) and cached, so the bar starts instantly.
- **Drag to reorder.** Right-click an icon to run it as administrator, open its location, rename it, change its icon, add a separator or remove it.
- **Six styles:** Gamer RGB (a rainbow running along the border), Gamer GX, Neon in your color, Dark, Light and Glass. Three shapes: angled, rounded or square.
- **Settings apply instantly**, no Apply button: side (right or left), display, position, icon size, zoom, names, show and hide delays, language (Spanish or English) and start with Windows.
- **Stays out of the way:** it hides itself with full-screen games and videos on its display.
- **Lightweight:** no GPU, never steals focus, not in Alt+Tab. Hidden, it uses 0.02 % CPU with the rainbow and 0 % without it.

| Details | Settings |
|---|---|
| ![First run, names, sizes](docs/capturas/otras.png) | ![Settings window](docs/capturas/ajustes_en.png) |

## Install

1. Download **Lateral-Setup.exe** from the [releases page](https://github.com/amper217/Lateral/releases/latest).
2. Open it and click **Install**. No administrator rights needed.
3. Lateral shows up on the right edge of your screen. Drop your apps on it.

Closed it? Open it from the Start menu. If it's already running, opening it again opens its Settings.

Uninstall it from *Settings > Apps* like any program.

Windows SmartScreen may warn that it's an uncommon program: click *More info > Run anyway*.

### Automatic updates (optional)

Off by default. If you turn them on in Settings, once a day it checks this repository and **only installs versions signed by the author**: the zip carries a 3072-bit RSA signature that is checked before opening it.

## Where your stuff lives

Everything sits next to `Lateral.exe` (with the installer, in `%LOCALAPPDATA%\Lateral`): `lateral.txt` (your apps), `ajustes.txt` (your settings) and `iconos\` (the icon cache). Files are saved through a temporary file and keep a `.bak`, so a power cut never loses them.

## Build

All you need is Windows: it uses the C# compiler that ships with .NET Framework 4.x.

```powershell
.\compilar.ps1 -Prueba
```

It builds `Lateral_nueva.exe` and runs the windowless tests (`--prueba-datos`, `--prueba-iconos`, `--prueba-barra`, `--prueba-cpu`, `--vista`). `empaquetar.ps1` builds the release zip and `Lateral-Setup.exe`, and tests the installer with `/probar`.

## License

MIT. See [LICENSE](LICENSE).
