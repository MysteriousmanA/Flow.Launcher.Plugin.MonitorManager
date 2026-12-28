# Monitor Manager for Flow Launcher

[简体中文](README.zh-CN.md) · [Installation](#installation) · [Commands](#commands) · [Testing](#testing)

A [Flow Launcher](https://github.com/Flow-Launcher/Flow.Launcher) plugin for Windows with two ways to manage windows across physical monitors.

- **Show one desktop.** With a game on monitor 1, a browser on 2 and an editor on 3, run `desk 2` to minimize the browser. Run it again to bring the browser back. Windows on 1 and 3 stay in place.
- **Work through a single remote screen.** If your remote client only shows monitor 2, run `desk move 2` to bring eligible windows from the other monitors into view. Use Alt+Tab to switch between them. Run `desk undo` before disconnecting to put them back.

## Commands

Open Flow Launcher, type a command and press Enter on the desired result. Start with `desk` to check the monitor numbers. The plugin uses the number in each Windows display device name (for example, `DISPLAY2`), which can differ from the labels in Display Settings.

| Command | Action |
| --- | --- |
| `desk` | List monitors by number and resolution, with the monitor under the pointer first. |
| `desk 2` | Show the desktop on monitor 2. Repeat to restore the windows minimized by that command. |
| `desk all` | Show the desktop on every monitor that still has no active toggle. |
| `desk restore` | Restore windows minimized by the plugin across all monitors. |
| `desk move` | List destination monitors, with the one under the pointer first. |
| `desk move 2` | Gather eligible windows on monitor 2. Leave windows already there in place. |
| `desk undo` | Return moved windows to their original monitors, positions, sizes and maximized states where possible. |

**Restore before quitting Flow.** The plugin keeps both histories in memory. If you gathered windows and then minimized them, run `desk restore` first and `desk undo` second.

## Installation

Build from source on Windows with the [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0). This plugin targets `net9.0-windows10.0.19041.0` and uses `Flow.Launcher.Plugin` 5.3.2. You can build it independently of the Flow Launcher repository.

```shell
git clone https://github.com/MysteriousmanA/Flow.Launcher.Plugin.MonitorManager.git
cd Flow.Launcher.Plugin.MonitorManager
dotnet build MonitorManager.sln -c Release
```

1. Exit Flow Launcher from its tray menu.
2. Create the plugin directory below for your installation.
   - Standard installation — `%APPDATA%\FlowLauncher\Plugins\MonitorManager`
   - Portable installation — `UserData\Plugins\MonitorManager` beside `Flow.Launcher.exe`
3. Copy these four files from `src/bin/Release/net9.0-windows10.0.19041.0/` directly into that directory.

   ```text
   MonitorManager/
   ├── plugin.json
   ├── monitor.png
   ├── Flow.Launcher.Plugin.MonitorManager.dll
   └── Flow.Launcher.Plugin.MonitorManager.deps.json
   ```

4. Start Flow Launcher and type `desk`. Check the monitor list before pressing Enter.

To uninstall, restore your windows, exit Flow and remove the `MonitorManager` plugin directory.

## Window handling

- **Showing the desktop** minimizes eligible top-level windows. The desktop stays at its normal level, so new windows can still open over it. A window spanning multiple monitors belongs to the one with the largest overlap and minimizes as a whole.
- **Moving windows** preserves their relative position in the work area and shrinks oversized windows where possible. Moving a maximized window can change focus or stacking order. Some apps enforce a minimum size or reject moves.
- **Undo** remembers each window's position before its first move, even after repeated gathers. It skips closed windows and windows you moved to a different monitor yourself. If a window is minimized or its original monitor is disconnected, restore the window or reconnect the monitor and retry `desk undo`.
- **Exceptions** include minimized, hidden, always-on-top, tool, non-minimizable and borderless full-screen windows, plus Flow's own windows. Windowed games may still be affected. Opening Flow can take focus from an exclusive full-screen game.

The plugin registers no global hotkey and sends no window data over the network. Search results are available in English and Chinese.

## Testing

After the Release build, run the unit tests with:

```shell
dotnet test MonitorManager.sln -c Release --no-build
```

For the optional native tests, use an interactive Windows session. The tests create temporary windows on each monitor and restrict state changes to those windows. The move test needs at least two monitors.

```shell
dotnet test MonitorManager.sln -c Release --no-build --filter FullyQualifiedName~RealMonitor
```
