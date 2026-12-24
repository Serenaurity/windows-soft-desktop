# windows-soft-desktop

[ภาษาไทย](README.th.md)

Rounded corners that stay round on Windows 11, plus the desktop configuration they were made for.

Windows 11 squares off a window's corners when you maximize or snap it. **soft-maximize** is a small background program that puts the window in the same place with a 6 px gap instead, so the corners stay round. It also fades the windows you are not using.

> **Experimental.** Tested on one Windows 11 PC, mostly with test windows. Full-screen video and many everyday apps have not been checked yet.

## soft-maximize

- Maximize a window as usual and it fills the screen with a small gap. Maximize again to get the old size back.
- Snap windows side by side and they keep their place, with a gap and round corners.
- Unfocused windows fade slightly. This is optional.
- One C# file, compiled by the compiler that ships with Windows. No SDK, no admin rights, no network access.

### Install

Download or clone the repository, read the scripts, then run this in its folder:

```powershell
powershell -ExecutionPolicy Bypass -File .\soft-maximize\install.ps1
```

It builds the program into `%LOCALAPPDATA%\SoftMaximize` and adds a scheduled task named `SoftMaximize` that starts it at logon. Add `-NoDim` to turn off fading.

To remove it:

```powershell
powershell -ExecutionPolicy Bypass -File .\soft-maximize\uninstall.ps1
```

### Commands

| Command | What it does |
|---|---|
| `soft-maximize.exe` | Watch all windows in the background |
| `soft-maximize.exe nodim` | The same, without fading |
| `soft-maximize.exe toggle` | Toggle the current window once |
| `soft-maximize.exe undim` | Make faded windows solid again |

To change the gap or the fade, edit `GAP` or `DIM` in `soft-maximize.cs` and install again.

### Known limits

- A normal process cannot change windows that run as administrator, so those are left alone.
- Windows without a resizable frame, such as many games, are skipped.
- A window that is no longer snapped does not resize together with its neighbour.

## Desktop configuration

Back up your own files before copying these over them.

| File | Copy to | Made for |
|---|---|---|
| `config/yasb/*` | `%USERPROFILE%\.config\yasb\` | [YASB](https://github.com/amnweb/yasb) 2.1.0 |
| `config/komorebi/komorebi.json` | `%USERPROFILE%\` | [komorebi](https://github.com/LGUG2Z/komorebi) 0.1.41 |
| `config/komorebi/whkdrc` | `%USERPROFILE%\.config\` | [whkd](https://github.com/LGUG2Z/whkd) 0.2.10 |
| `config/flow-launcher/Mocha Desktop.xaml` | `%APPDATA%\FlowLauncher\Themes\` | [Flow Launcher](https://github.com/Flow-Launcher/Flow.Launcher) 2.1.4 |

After copying:

1. Install the JetBrainsMono Nerd Font. The bar and the Flow theme use `JetBrainsMono NFP`.
2. Run `komorebic fetch-asc` to download the `applications.json` that `komorebi.json` points to.
3. For the weather widget, get a free key from [weatherapi.com](https://www.weatherapi.com/), store it in the `YASB_WEATHER_API_KEY` environment variable, and change `location` in `config.yaml`.
4. In `config.yaml`, change the wallpaper folder, the disk letters and the Zen Browser button if yours differ.

komorebi is set to let every new window float, so it adds borders, workspaces and shortcuts without tiling anything. `Alt+Shift+F` toggles soft-maximize and needs it installed.

This desktop also runs [Buttery Taskbar](https://github.com/CrypticButter/ButteryTaskbar) with its default settings. That project is archived.

## License

`soft-maximize` is MIT. The configuration files build on other projects and the komorebi files are not MIT, see [THIRD-PARTY.md](THIRD-PARTY.md).
