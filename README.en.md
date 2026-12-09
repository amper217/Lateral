# Lateral

**A side bar for your apps and games on Windows.** It sticks to the edge of your screen, hides to a 9 px strip and slides out on hover. Free, no ads, no accounts.

[Español](README.md)

**[⬇ Download Lateral-Setup.exe](https://github.com/amper217/Lateral/releases/latest/download/Lateral-Setup.exe)** · Windows 10 and 11 · open it on your computer, not on your phone.

If Windows says *"Windows protected your PC"*, click **More info** and then **Run anyway**. It shows up because Lateral is new and not widely known, not because something is wrong with it.

![Lateral in its six styles](docs/capturas/rgb.png)

## What it does

- **Add apps by dropping them on it.** An .exe, a shortcut, a Steam or Epic shortcut, a folder or any file. It lands right where you drop it, even on the hidden strip.
- **Automatic, high-resolution icons.** Taken from the program itself (256 px) and cached, so the bar starts instantly.
- **Drag to reorder.** Right-click an icon to run it as administrator, open its location, rename it, change its icon, add a separator or remove it.
- **Special shortcuts:** Windows Start, Search, the Recycle Bin (right-click to empty it), PowerShell normal or as administrator, Terminal, Show desktop, Settings, Control Panel, Lock, Restart and Shut down.
- **Folders and stacks:** a folder opens in its own panel, with the columns, sort order and hidden files you choose. Right-click a file for the Windows menu, or drag it out to copy it. A stack groups several apps in a single icon.
- **Open apps:** a dot marks the ones that are running, and a click brings them to the front, minimizes them or cycles their windows. If you want, apps you did not pin show up too, at the end or between your groups. Right-click to close their windows or end the task, like Task Manager.
- **Keyboard shortcut** to show or hide it (Ctrl+Alt+L by default) and, if you want, it hides the Windows taskbar.
- **When the icons don't fit**, they shrink or the bar scrolls: your choice.
- **Icon next to the clock:** one click opens Settings; right-click to show or hide the bars and Cenit, check for updates, restart or quit Lateral (and the Windows taskbar comes back as it was).
- **Seventeen styles:** Gamer RGB (a rainbow running along the border), Aurora, Sunset, Ocean, Gamer GX, Neon in your color, Dark, Light, Glass, Dark glass and White glass, plus six solid material styles with their own trim: wood (like a ship's deck, with railings), water, metal, earth, lava and ice. Three shapes: angled, rounded or square.
- **An optional sticker:** a creature peeking over the edge of the bar with its hands resting on it. Eight to choose from, illustrated or in pixel art.
- **Settings apply instantly**, no Apply button: side (right or left), display, position, icon size, zoom, names, show and hide delays, language (Spanish or English) and start with Windows.
- **Cenit, a top bar (on by default, can be turned off in Settings):** the app in front, the music playing, the hidden tray icons, network, volume, battery, a one-click headphones/speaker switch, the date and time, and PC usage (CPU, RAM, GPU, VRAM, network and disk). Each part goes left, center or right. Its clipboard keeps what you copied last (up to 10: text, images or files), copies something again with a click, and anything you pin stays. It has its own style, colors, transparency, font, height, floating mode, themes you save and copy to another PC, and it can auto-hide.
- **It can reserve its space** like the taskbar, so windows don't end up under it.
- **Stays out of the way:** it hides itself with full-screen games and videos on its display (not with maximized windows), and the Windows key brings it back.
- **Microsoft Store apps** show their icon and open windows too.
- **Lightweight:** no GPU, never steals focus, not in Alt+Tab. Hidden, the bar uses 0 % CPU: the colored border only animates while the bar is open, and Windows tells it when something changes (volume, windows, network) instead of it asking every second.
- **Capped:** when you're not touching it, it enters Windows' efficiency mode and holds at most about 120 MB of physical memory; it never uses more than two cores, and if something keeps burning more than it should (CPU or memory), it restarts itself. Apps you open from it inherit none of this. The numbers adapt to your PC's memory and cores, and you can change them or turn them off in Settings → General → Resource use.

| Details | Settings |
|---|---|
| ![First run, names, sizes](docs/capturas/otras.png) | ![Settings window](docs/capturas/ajustes_en.png) |

![Wood, water, metal, earth, lava and ice backgrounds, with stickers](docs/capturas/materiales.png)

## Install

1. Download **[Lateral-Setup.exe](https://github.com/amper217/Lateral/releases/latest/download/Lateral-Setup.exe)** on your computer. It's all you need: the other files on the [releases page](https://github.com/amper217/Lateral/releases/latest) (the .zip, the .sig, the PDF and the source code) aren't needed.
2. Open it. If you see *"Windows protected your PC"*, click **More info** and then **Run anyway**.
3. Click **Install**. No administrator rights needed.
4. Lateral shows up on the right edge of your screen with a box that says *Drop your apps here*: drag your programs and games onto it. Once it has apps it hides at the edge; move the mouse there and it slides out. The bar at the top is Cenit, also part of Lateral (turn it off in Settings).

Closed it? Open it from the Start menu. If it's already running, opening it again opens its Settings.

Uninstall it from *Settings > Apps* like any program.

**How do I use it?** The [user guide](docs/guia/Guia-de-uso-Lateral.pdf) (PDF, in Spanish) covers everything: adding and arranging apps, stacks and folders, styles and stickers, position, multiple bars, Cenit, the icon next to the clock, and a FAQ.

### Automatic updates (optional)

Off by default. If you turn them on in Settings, once a day it checks this repository and **only installs versions signed by the author**: the zip carries a 3072-bit RSA signature that is checked before opening it. To skip the wait, *Settings > General > Check for updates* checks right away, even when they're off.

### Moving your apps

*Settings > Apps > Export barra.txt…* saves a bar's apps with their icons (in a folder next to the file), and *Import barra.txt…* loads them on another bar or another PC.

## Where your stuff lives

Everything sits next to `Lateral.exe` (with the installer, in `%LOCALAPPDATA%\Lateral`): `lateral.txt` (your apps), `ajustes.txt` (your settings), `iconos\` (the icon cache) and `pilas\` (what you put in each stack). Files are saved through a temporary file and keep a `.bak`, so a power cut never loses them.

## Build

The source is here so you can review it. You may build it on your own computer, but not distribute modified versions (see the license).

All you need is Windows: it uses the C# compiler that ships with .NET Framework 4.x.

```powershell
.\compilar.ps1 -Prueba
```

It builds `Lateral_nueva.exe` and runs the windowless tests (`--prueba-datos`, `--prueba-iconos`, `--prueba-barra`, `--prueba-cpu`, `--vista`). `empaquetar.ps1` builds the release zip and `Lateral-Setup.exe`, and tests the installer with `/probar`.

## License

Free of charge, all rights reserved. Use it anywhere and share the official installer; the source is published for review, not for copying. Lateral is developed by its author only, so pull requests are not accepted. Bugs and ideas are welcome: open an Issue. See [LICENSE](LICENSE).
