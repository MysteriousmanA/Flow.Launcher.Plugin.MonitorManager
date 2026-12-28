# Monitor Manager for Flow Launcher

[Download v0.3.1](https://github.com/MysteriousmanA/Flow.Launcher.Plugin.MonitorManager/releases/download/v0.3.1/MonitorManager-0.3.1.zip) · [简体中文](README.zh-CN.md) · [Installation](#installation) · [Commands](#commands) · [Shortcuts](#query-shortcuts) · [Testing](#testing)

Manage windows across physical monitors with [Flow Launcher](https://github.com/Flow-Launcher/Flow.Launcher) on Windows. Type `window hide` or `window move` and [choose a screen](#choose-a-monitor) with the pointer, keyboard or layout diagram.

- **Show one desktop.** With a game on monitor 1, a browser on 2 and an editor on 3, run `window hide 2` to minimize the browser. Run it again to bring the browser back. Windows on 1 and 3 stay in place.
- **Work through a single remote screen.** If your remote client only shows monitor 2, run `window move 2` to bring eligible windows from the other monitors into view. Use Alt+Tab to switch between them. Run `window undo` before disconnecting to put them back.

<img src="docs/picker-en.png" width="560" alt="The picker on monitor 1 targets primary monitor 2, with a portrait monitor on the right">

*The picker on monitor 1 targets monitor 2 in this simulated three-screen layout.*

## Pixel cat menu (v0.5.0)

Build v0.5.0 from source to use the cat. The v0.3.1 download above does not include it. The cat starts with Flow in the lower-right corner of the primary monitor.

- In v0.6.0, right-click the cat and choose **Layout**. Check at least one shortcut, then use the arrows to change the clockwise order from the top. The preview updates as you edit. **Save** keeps the layout across restarts. Use **Reset** and save to restore all eight actions. Flow commands and query shortcuts stay available.
- Starting in v0.6.1, scroll down in **Layout** and check a numbered action such as **Toggle 2**. After saving, click **Hide 2** or **Restore 2** directly. You can also pin Send, Gather, transfers and swaps to specific monitors. Keep up to eight shortcuts. Offline shortcuts are inactive.
- Click the cat to open the radial menu. Click again or leave it idle for 10 seconds to close it. Drag between monitors to save a new position.
- In v0.5.1, hover over a numbered button to highlight the physical display with its number, resolution and action. Amber marks the source and mint marks the destination. A swap shows both displays with their partner numbers. Move away to dismiss the preview. Only a click commits the action.
- **Send** moves the window active before opening the menu. **Transfer** asks for a source, then a destination. **Swap** asks for confirmation with two monitors or lets you choose a pair with more displays.
- **Toggle** hides or restores one monitor and offers **Hide all**. **Gather**, **Restore**, **Rescue** and **Undo** share the same behavior and history as the commands below. Rescue cannot be undone.
- Right-click to hide or reset the cat. To bring it back, enable **Show pixel cat shortcut menu** in Flow's Monitor Manager plugin settings.

## Protected processes (v0.5.2)

Starting with v0.5.3, right-click the cat, choose **Protection**, check apps and click **Save**. Search by window title or executable name. **Refresh** updates the list without discarding selections. Windows with the same executable share a checkbox. Protected apps remain listed when closed. Uncheck and save to remove them, or press Esc to cancel. Window titles are only used for display and search.

You can also open Monitor Manager in Flow's plugin settings. Enter one process name per line and click **Save protected processes** to apply immediately. The default entry `exefile.exe` covers every EVE client, including newly launched instances. Names match exactly, ignoring case and the optional `.exe` suffix. Save an empty list to disable protection.

Both the cat and Flow commands skip protected windows for Send, Gather, Transfer, Swap, Rescue and Undo. With protection enabled, windows whose process names cannot be read are skipped too. Hide and Restore remain available. Protection leaves windows on their current displays. It cannot prevent Windows or other applications from moving them.

## Commands

Open Flow Launcher, type a command and press Enter on the desired result. Type `window` for the menu. Use `window hide` or `window move` to check monitor numbers. The plugin uses the number in each Windows display device name (for example, `DISPLAY2`), which can differ from the labels in Display Settings.

| Command | Action |
| --- | --- |
| `window` | List all window actions. |
| `window hide` | Open the picker to hide or restore windows on one monitor. |
| `window hide 2` | Show the desktop on monitor 2. Repeat to restore the windows minimized by that command. |
| `window hide all` | Show the desktop on all monitors, skipping those already cleared by the plugin. |
| `window restore` | Restore windows minimized by the plugin across all monitors. |
| `window move` | Open the picker to choose where to gather windows. |
| `window move 2` | Gather eligible windows on monitor 2. Leave windows already there in place. |
| `window send 2` | Move only the window active before opening Flow to monitor 2. |
| `window move 1 2` | Move eligible windows from monitor 1 to monitor 2, leaving other monitors alone. |
| `window swap 1 2` | Exchange eligible windows between monitors 1 and 2. |
| `window rescue` | Center fully off-screen windows on the primary monitor after disconnecting a display. Partially visible and minimized windows stay put. |
| `window undo` | Return moved windows to their original monitors, positions, sizes and maximized states where possible. |

The four new commands require v0.4.0. The v0.3.1 download above does not include them. Use `window send` to list destinations or `window swap` to list pairs. If no eligible active window was recorded, switch back to the intended window and reopen Flow. The plugin never substitutes another window.

`send`, `move` and `swap` share the same undo history. Undo returns each window to its first recorded layout. Rescue cannot be undone to avoid sending windows off screen again.

**Restore before quitting Flow.** The plugin keeps both histories in memory. If you gathered windows and then minimized them, run `window restore` first and `window undo` second.

## Choose a monitor

Type `window hide` or `window move` and press Enter on the first result. The picker starts on the monitor under the pointer. Windows stay in place until you confirm.

- **Local monitors** — Move the pointer across screens, check the highlighted border and left-click outside the diagram to select that screen.
- **Over remote access** — Click a numbered tile on the visible screen to select any monitor. Every screen shows the same scaled diagram of your monitor layout. No desktop images are captured.
- **Keyboard** — Navigate by physical direction with the arrow keys or cycle with Tab and Shift+Tab. Press Enter to confirm.
- **Cancel** — Press Esc or right-click. Switching apps, a display change or 45 seconds of inactivity also cancels selection.

## Query shortcuts

Flow Launcher can expand `wh2` to `window hide 2`. After installing the plugin, add the shortcuts you want in Flow Launcher. Flow saves them in your local settings.

1. Open **Settings → Hotkeys → Custom Query Shortcuts** in Flow Launcher and click **Add**.
2. Enter `wh2` in **Shortcut** and `window hide 2` in **Expansion**, then click **Done**.
3. Add each remaining shortcut you want as a separate entry using the table below.

| Shortcut | Expansion | Action |
| --- | --- | --- |
| `wh` | `window hide` | Choose a monitor to hide or restore its windows. |
| `wh1` | `window hide 1` | Hide or restore windows on monitor 1. |
| `wh2` | `window hide 2` | Hide or restore windows on monitor 2. |
| `wm` | `window move` | Choose where to gather windows. |
| `wm1` | `window move 1` | Gather windows on monitor 1. |
| `wm2` | `window move 2` | Gather windows on monitor 2. |
| `ws` | `window send` | Choose a destination for the previous active window |
| `ws1` | `window send 1` | Send the previous active window to monitor 1 |
| `ws2` | `window send 2` | Send the previous active window to monitor 2 |
| `wx` | `window swap` | Choose two monitors to swap |
| `wx12` | `window swap 1 2` | Swap windows on monitors 1 and 2 |
| `wx21` | `window swap 2 1` | Swap the same pair as wx12 |
| `wm12` | `window move 1 2` | Move windows only from monitor 1 to monitor 2 |
| `wm21` | `window move 2 1` | Move windows only from monitor 2 to monitor 1 |
| `wres` | `window rescue` | Recover fully off-screen windows on the primary monitor |
| `wr` | `window restore` | Restore windows minimized by the plugin. |
| `wu` | `window undo` | Undo window moves and restore the layout. |

To test without moving any windows, type `wm` in Flow, press Enter on the first result, then press Esc to close the picker.

Each shortcut matches a complete query. Check the numbers listed under `window hide` and add a separate entry for each monitor you use. For example, map `wm3` to `window move 3` for monitor 3.

[Window Manager](https://github.com/Jack251970/Flow.Launcher.Plugin.WindowManager) also uses `wm` by default. If you use both plugins, try `wmg` as your shortcut for `window move` to keep both commands available.

## Installation

Requires Windows and Flow Launcher 2.1.4 or later. To install manually, follow these steps.

1. Download [MonitorManager-0.3.1.zip](https://github.com/MysteriousmanA/Flow.Launcher.Plugin.MonitorManager/releases/download/v0.3.1/MonitorManager-0.3.1.zip). The archive contains the compiled plugin.
2. Restore your window layout before upgrading, then exit Flow Launcher from its tray menu.
3. Create or open the plugin directory for your installation.
   - Standard installation — `%APPDATA%\FlowLauncher\Plugins\MonitorManager`
   - Portable installation — `UserData\Plugins\MonitorManager` beside `Flow.Launcher.exe`
4. Extract all files directly into that directory, replacing existing files when upgrading. Keep `plugin.json` at the top level.

   ```text
   MonitorManager/
   ├── LICENSE
   ├── plugin.json
   ├── monitor.png
   ├── Flow.Launcher.Plugin.MonitorManager.dll
   └── Flow.Launcher.Plugin.MonitorManager.deps.json
   ```

5. Start Flow Launcher and type `window` to check that the menu appears.

**Upgrading from an earlier version** — Since v0.3.0, the only keyword is `window`. Flow may keep your old setting. Under Settings → Plugins → Monitor Manager, set the keyword to `window` and update any custom hotkey queries.

To uninstall, restore your windows, exit Flow and remove the `MonitorManager` plugin directory.

## Window handling

- **Showing the desktop** minimizes eligible top-level windows. The desktop stays at its normal level, so new windows can still open over it. A window spanning multiple monitors belongs to the one with the largest overlap and minimizes as a whole.
- **Moving windows** preserves their relative position in the work area and shrinks oversized windows where possible. Moving a maximized window can change focus or stacking order. Some apps enforce a minimum size or reject moves.
- **Undo** remembers each window's position before its first move, even after repeated gathers. It skips closed windows and windows you moved to a different monitor yourself. If a window is minimized or its original monitor is disconnected, restore the window or reconnect the monitor and retry `window undo`.
- **Exceptions** include minimized, hidden, always-on-top, tool, non-minimizable and borderless full-screen windows, plus Flow's own windows. Windowed games may still be affected. Opening Flow can take focus from an exclusive full-screen game.

The plugin registers no global hotkey and sends no window data over the network. Search results are available in English and Chinese.

## Build from source

Build from source on Windows with the [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0). This plugin targets `net9.0-windows10.0.19041.0` and uses `Flow.Launcher.Plugin` 5.3.2. You can build it independently of the Flow Launcher repository.

```shell
git clone https://github.com/MysteriousmanA/Flow.Launcher.Plugin.MonitorManager.git
cd Flow.Launcher.Plugin.MonitorManager
dotnet build MonitorManager.sln -c Release
```

Copy the four plugin files from `src/bin/Release/net9.0-windows10.0.19041.0/` and `LICENSE` from the repository root into the [plugin directory](#installation).

## Testing

After building, run the unit tests from the repository root.

```shell
dotnet test MonitorManager.sln -c Release --no-build
```

For the optional native tests, use an interactive Windows session. The tests briefly show the picker and use dedicated test windows for hiding, moving and restoring. The move test needs at least two monitors.

```shell
dotnet test MonitorManager.sln -c Release --no-build --filter FullyQualifiedName~RealMonitor
```

## License

Licensed under the [MIT License](LICENSE).
