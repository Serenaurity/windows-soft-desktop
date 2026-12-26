# windows-soft-desktop

[ภาษาไทย](README.th.md)

Rounded corners that stay round on Windows 11, plus the desktop configuration they were made for.

Windows 11 squares off a window's corners when you maximize or snap it. **soft-maximize** is a small background program that puts the window in the same place with a 6 px gap instead, so the corners stay round. It also fades the windows you are not using. **desktop-fx** adds small falling effects, such as snow, behind the window you are working in.

[![Desktop demo: round corners, faded windows and falling effects](media/showcase.webp)](media/showcase.mp4)

[Watch it in 1080p](media/showcase.mp4) (29 seconds, no sound)

> **Experimental.** Tested on one Windows 11 PC, mostly with test windows. Full-screen video, games, multiple monitors and many everyday apps have not been checked yet.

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
| `soft-maximize.exe guard` | Watch, and start again within a second or so after a crash. Used at logon, add `nodim` for no fading |
| `soft-maximize.exe toggle` | Toggle the current window once |
| `soft-maximize.exe undim` | Make faded windows solid again |
| `soft-maximize.exe off` | Stop, and make faded windows solid again |

To change the gap or the fade, edit `GAP` or `DIM` in `soft-maximize.cs` and install again.

### Known limits

- A normal process cannot change windows that run as administrator, so those are left alone.
- Windows without a resizable frame, such as many games, are skipped.
- A window that is no longer snapped does not resize together with its neighbour.

## desktop-fx

Six small effects: `snow`, `sakura`, `rain`, `firefly`, `lantern` (Thai sky lanterns) and `star` (with a shooting star now and then).

- They fall behind the focused window and in front of the others. Clicks pass through.
- Drawing stops while the focused window covers the screen. In between, it used about 1% of a Ryzen 5 5600H. For memory, see [Memory use](#memory-use). GPU load has not been measured.
- They hide for full-screen windows. They are also written to hide while the PC is locked and to halve the frame rate on battery, but those two have not been tested.
- They do show up in screenshots and screen sharing.

### Install

```powershell
powershell -ExecutionPolicy Bypass -File .\desktop-fx\install.ps1 -Effect snow
```

It builds the program into `%LOCALAPPDATA%\desktop-fx` and adds a scheduled task named `DesktopFx` that starts the last used effect at logon. Add `-NoLogon` to skip the task. To remove everything, run `desktop-fx\uninstall.ps1` the same way.

### Use

Add this line to your PowerShell profile for a short command:

```powershell
function fx { & "$env:LOCALAPPDATA\desktop-fx\desktop-fx.exe" @args }
```

| Command | What it does |
|---|---|
| `fx sakura` | Start an effect, replacing the running one |
| `fx snow amount=2 speed=0.5 size=1.5 opacity=0.6` | The same with options, 1 is normal |
| `fx last` | Start the last used effect again |
| `fx off` | Fade out and stop |

## Desktop configuration

Back up your own files before copying these over them.

| File | Copy to | Made for |
|---|---|---|
| `config/yasb/*` | `%USERPROFILE%\.config\yasb\` | [YASB](https://github.com/amnweb/yasb) 2.1.0 |
| `config/komorebi/komorebi.json` | `%USERPROFILE%\` | [komorebi](https://github.com/LGUG2Z/komorebi) 0.1.41, optional |
| `config/komorebi/whkdrc` | `%USERPROFILE%\.config\` | [whkd](https://github.com/LGUG2Z/whkd) 0.2.10, optional |
| `config/flow-launcher/Mocha Desktop.xaml` | `%APPDATA%\FlowLauncher\Themes\` | [Flow Launcher](https://github.com/Flow-Launcher/Flow.Launcher) 2.1.4 |

After copying:

1. Install the JetBrainsMono Nerd Font. The bar and the Flow theme use `JetBrainsMono NFP`.
2. Only if you use komorebi: run `komorebic fetch-asc` to download the `applications.json` that `komorebi.json` points to.
3. For the weather widget, get a free key from [weatherapi.com](https://www.weatherapi.com/), store it in the `YASB_WEATHER_API_KEY` environment variable, and change `location` in `config.yaml`.
4. In `config.yaml`, change the wallpaper folder, the disk letters and the Zen Browser button if yours differ.

**komorebi is optional**, and this desktop no longer uses it. Round corners, gaps, fading and the falling effects do not need it. If you add it, it is set to let every new window float, so you get coloured borders, workspaces and shortcuts without tiling. Without it, the bar hides the workspace buttons.

In `whkdrc`, `Alt+Shift+F` toggles soft-maximize and needs it installed. Nearly all the other shortcuts need komorebi, so remove them if you only use whkd.

This desktop also runs [Buttery Taskbar](https://github.com/CrypticButter/ButteryTaskbar) with its default settings. That project is archived.

### Memory use

| Program | In RAM | Reserved |
|---|---:|---:|
| Flow Launcher | 70 MB | 162 MB |
| YASB | 27 MB | 108 MB |
| desktop-fx | 15 MB | 35 MB |
| Buttery Taskbar | 6 MB | 34 MB |
| soft-maximize | 3 MB | 45 MB |
| whkd | under 1 MB | 2 MB |
| **Total** | **122 MB** | **386 MB** |

- Measured once on 2026-12-26 on a PC with 16 GB of RAM, after the programs had been open for several hours. It is the average of 10 readings over about 20 seconds.
- "In RAM" is each program's private working set. Windows shrinks it for idle programs, so expect more right after logon. "Reserved" is all the memory a program has asked for, including parts Windows has compressed or moved to disk.
- komorebi is optional and was not running, so it is not in the table or the total. soft-maximize is two processes (`guard` and the watcher), and desktop-fx was showing `rain`.

## License

`soft-maximize` and `desktop-fx` are MIT. The configuration files build on other projects and the komorebi files are not MIT, see [THIRD-PARTY.md](THIRD-PARTY.md).
