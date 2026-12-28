# Monitor Manager 多屏窗口管理

[下载 v0.3.1 安装包](https://github.com/MysteriousmanA/Flow.Launcher.Plugin.MonitorManager/releases/download/v0.3.1/MonitorManager-0.3.1.zip) · [English](README.md) · [安装](#安装) · [命令](#命令) · [配置缩写](#配置查询缩写) · [测试](#测试)

这是一个适用于 Windows 多显示器环境的 [Flow Launcher](https://github.com/Flow-Launcher/Flow.Launcher) 插件。输入 `window hide` 或 `window move`，就能用鼠标、键盘或[屏幕布局图](#选择目标屏幕)选择显示器。

- **只看一块屏幕的桌面。** 1 号屏玩游戏，2 号屏开着浏览器，3 号屏写代码。执行 `window hide 2` 收起浏览器，再执行一次就能恢复。1、3 号屏上的窗口留在原位。
- **远控软件只能看到一块屏幕。** 如果远端只能看到 2 号屏，执行 `window move 2` 把其他屏幕上符合条件的窗口移过来。用 Alt+Tab 切换重叠的窗口，断开远控前执行 `window undo` 恢复原布局。

<img src="docs/picker-zh.png" width="560" alt="在 1 号屏上通过布局图选择 2 号主屏作为窗口集中目标，右侧为竖屏">

*上图使用模拟的三屏布局，在 1 号屏上选择 2 号屏作为集中目标。*

## 像素猫快捷菜单（v0.5.0）

从源码构建 v0.5.0 后，默认会在主屏右下角显示一只像素猫。页面顶部的 v0.3.1 安装包不含桌宠。桌宠随 Flow 启动和退出。

- 从 v0.6.0 起，右键点击小猫 → **自定义布局**，勾选要保留的左键功能，用上下箭头调整顺序。预览从正上方开始顺时针排列。至少保留一项，点击**保存**后重启仍然生效。要恢复全部八项，点击**恢复默认**再保存。隐藏菜单项不影响 Flow 命令和捷径。
- 从 v0.6.1 起，在**自定义布局**中向下滚动，勾选带屏幕编号的功能，例如“收起/恢复 2”。保存后，点击“收起 2”直接显示 2 号屏桌面，再点击“恢复 2”即可复原。也可固定单窗移动、集中窗口、指定来源移动和两屏交换。最多保留 8 项，屏幕离线时按钮不会执行。
- 左键单击小猫打开环形菜单。再次点击小猫或等待 10 秒无操作即可收起。拖动小猫可以跨屏移动，松开后自动记住位置。
- 从 v0.5.1 起，鼠标悬停在屏幕编号按钮上即可预览对应实体屏幕的边框、编号、分辨率和操作。橙色表示来源，薄荷绿表示目标。交换时两屏会同时标注对方编号。移开鼠标取消预览，点击才执行。
- 点击“单窗移动”后选目标屏幕，移动的是打开菜单前的活动窗口。“指定来源”先选来源屏，再选目标屏。“两屏交换”在双屏时只需确认一次，多屏时可以逐个选屏。
- “收起/恢复”可按屏幕切换或全部收起。“集中窗口”“全部恢复”“找回窗口”和“撤销移动”与下方命令共用操作记录。找回操作不可撤销。
- 右键点击小猫可以隐藏或重置位置。要重新显示，请在 Flow 设置的插件列表打开 Monitor Manager，勾选“显示像素猫快捷菜单”。

## 窗口移动保护名单（v0.5.2）

从 v0.5.3 起，右键点击像素猫 → **保护名单**，勾选要保护的程序，点击**保存**即可生效。可以按窗口标题或进程名搜索，点击**刷新**更新窗口列表。多个同名进程合并为一项。已保护但未运行的程序仍会列出，取消勾选并保存即可移除。按 Esc 或取消放弃更改。窗口标题仅用于显示和搜索。

也可在 Flow 设置的插件列表中打开 Monitor Manager，在“窗口移动保护名单”中每行填写一个进程名，点击“保存保护名单”立即生效。默认保护 EVE 的 `exefile.exe`，多个客户端及重启后新开的窗口都适用。进程名完整匹配，忽略大小写和末尾的 `.exe`。清空并保存可关闭保护。

桌宠和命令都会跳过受保护窗口，包括单窗移动、集中、指定来源移动、交换、找回和撤销。名单非空时，进程名无法读取的窗口也会跳过。收起和恢复仍可使用。插件保留窗口当前所在屏幕，不会主动将窗口拉回主屏，也无法阻止系统或其他程序移动窗口。

## 命令

唤起 Flow Launcher，输入命令，选中结果后按 Enter。输入 `window` 查看操作菜单，输入 `window hide` 或 `window move` 核对屏幕编号。插件使用 Windows 显示设备名末尾的数字，例如 `DISPLAY2` 对应 2 号屏。这个编号可能与 Windows 显示设置中的标号不同。

| 命令 | 作用 |
| --- | --- |
| `window` | 列出所有窗口操作。 |
| `window hide` | 打开可视化选择器，选择要收起或恢复窗口的屏幕。 |
| `window hide 2` | 显示 2 号屏的桌面，再执行一次恢复这次收起的窗口。 |
| `window hide all` | 显示所有屏幕的桌面，跳过已用插件收起窗口的屏幕。 |
| `window restore` | 恢复所有屏幕上由插件收起、仍处于最小化状态的窗口。 |
| `window move` | 打开可视化选择器，选择窗口集中到哪块屏幕。 |
| `window move 2` | 把其他屏幕上符合条件的窗口移到 2 号屏，原本在 2 号屏的窗口保持不动。 |
| `window send 2` | 只将唤起 Flow 前的活动窗口移到 2 号屏。例如把正在看的浏览器窗口移到副屏。 |
| `window move 1 2` | 只将 1 号屏的普通窗口移到 2 号屏，其他屏幕不动。 |
| `window swap 1 2` | 交换 1、2 号屏的普通窗口，适合互换编辑器和参考资料的位置。 |
| `window rescue` | 拔掉外接屏后，将完全在屏幕外的普通窗口移回主屏中央。部分可见或已最小化的窗口不会移动。 |
| `window undo` | 尽量恢复被移动窗口原来的屏幕、位置、大小和最大化状态。 |

以上四条新增命令需要 v0.4.0，页面顶部的 v0.3.1 安装包不包含这些功能。输入 `window send` 可选目标屏，输入 `window swap` 可选屏幕组合。若没有记录到可移动的活动窗口，请先切回目标窗口，再唤起 Flow。插件不会改选其他窗口。

`send`、`move` 和 `swap` 共用撤销记录。`undo` 会恢复各窗口首次移动前的布局。`rescue` 不能撤销，以免窗口再次移出屏幕。

**退出或重启 Flow 前记得恢复窗口。** 两类记录都只保存在内存中。如果先集中了窗口，又显示了桌面，先用 `window restore` 展开窗口，再用 `window undo` 把它们移回原位。

## 选择目标屏幕

输入 `window hide` 或 `window move`，选中首项并按 Enter。默认选中鼠标所在屏幕，确认前不会调整窗口。

- **本地多屏** — 将鼠标滑到目标屏幕，检查高亮边框，在布局图以外单击左键确认。
- **远程控制** — 每块屏幕都显示相同的编号布局图，按显示器的实际位置和尺寸排列。点击编号就能选择远端看不到的屏幕。布局图只显示编号，不截取桌面内容。
- **键盘** — 方向键按布局切换，Tab 或 Shift+Tab 循环选择，Enter 确认。
- **取消** — 按 Esc 或单击右键。切换到其他应用、显示配置变化或 45 秒无操作也会取消。

## 配置查询缩写

Flow Launcher 可以把 `wh2` 展开为 `window hide 2`。安装插件后，你可以自行添加这些缩写。Flow 会将它们保存在本机设置中。

1. 打开 Flow Launcher 的 **设置 → 热键 → 自定义查询捷径**，点击 **添加**。
2. 在 **捷径** 中填写 `wh2`，在 **展开** 中填写 `window hide 2`，点击 **确认**。
3. 参照下表，将其他需要的缩写逐条添加到列表中。

| 捷径 | 展开 | 作用 |
| --- | --- | --- |
| `wh` | `window hide` | 选择要收起或恢复窗口的屏幕。 |
| `wh1` | `window hide 1` | 收起或恢复 1 号屏的窗口。 |
| `wh2` | `window hide 2` | 收起或恢复 2 号屏的窗口。 |
| `wm` | `window move` | 选择将窗口集中到哪块屏幕。 |
| `wm1` | `window move 1` | 将窗口集中到 1 号屏。 |
| `wm2` | `window move 2` | 将窗口集中到 2 号屏。 |
| `ws` | `window send` | 选择上一个活动窗口的目标屏幕 |
| `ws1` | `window send 1` | 将上一个活动窗口移到 1 号屏 |
| `ws2` | `window send 2` | 将上一个活动窗口移到 2 号屏 |
| `wx` | `window swap` | 选择要交换窗口的两块屏幕 |
| `wx12` | `window swap 1 2` | 交换 1、2 号屏的窗口 |
| `wx21` | `window swap 2 1` | 与 wx12 相同，交换两屏窗口 |
| `wm12` | `window move 1 2` | 只将 1 号屏的窗口移到 2 号屏 |
| `wm21` | `window move 2 1` | 只将 2 号屏的窗口移到 1 号屏 |
| `wres` | `window rescue` | 将完全在屏幕外的窗口找回主屏 |
| `wr` | `window restore` | 恢复插件在所有屏幕上收起的窗口。 |
| `wu` | `window undo` | 撤销窗口移动，恢复原布局。 |

想在不移动窗口的情况下验证配置，可以在 Flow 搜索框输入 `wm`，选中首项按 Enter，看到选屏界面后按 Esc 退出。

捷径按完整输入匹配。先输入 `window hide` 核对屏幕编号，再为需要的每个编号单独添加捷径。例如，想把窗口集中到 3 号屏，可添加 `wm3` → `window move 3`。

如果同时安装了 [Window Manager](https://github.com/Jack251970/Flow.Launcher.Plugin.WindowManager)，它的默认关键词也是 `wm`。可以改用 `wmg` 展开为 `window move`，避免覆盖它的入口。

## 安装

需要 Windows 和 Flow Launcher 2.1.4 或更高版本。以下步骤适用于手动安装。

1. 下载 [MonitorManager-0.3.1.zip](https://github.com/MysteriousmanA/Flow.Launcher.Plugin.MonitorManager/releases/download/v0.3.1/MonitorManager-0.3.1.zip)。安装插件无需编译源码。
2. 升级前先恢复窗口布局，再从系统托盘退出 Flow Launcher。
3. 根据安装方式创建或打开插件目录。
   - 普通版使用 `%APPDATA%\FlowLauncher\Plugins\MonitorManager`。
   - 便携版在 `Flow.Launcher.exe` 所在目录下创建 `UserData\Plugins\MonitorManager`。
4. 将 ZIP 中的所有文件直接解压到该目录，升级时覆盖旧文件。确保 `plugin.json` 位于插件目录的第一层。

   ```text
   MonitorManager/
   ├── LICENSE
   ├── plugin.json
   ├── monitor.png
   ├── Flow.Launcher.Plugin.MonitorManager.dll
   └── Flow.Launcher.Plugin.MonitorManager.deps.json
   ```

5. 重新启动 Flow Launcher，输入 `window`，确认能看到操作菜单。

**从旧版升级** — 从 v0.3.0 起，插件只使用 `window`。Flow 可能保留之前的关键词。请在「设置 → 插件 → Monitor Manager」中将关键词改为 `window`，并同步更新自定义快捷键中的查询文本。

卸载前先恢复窗口，退出 Flow Launcher，再移除 `MonitorManager` 插件目录。

## 窗口处理规则

- **显示桌面** 通过最小化普通顶层窗口实现。桌面壁纸和图标仍在原来的层级，新窗口也可以在目标屏幕上打开。跨屏窗口归属于与它重叠面积最大的屏幕，最小化时整个窗口都会收起。
- **集中窗口** 会尽量保留窗口在工作区内的相对位置和大小，放不下时尝试缩小。移动最大化窗口可能改变焦点或窗口前后顺序。部分程序会限制最小尺寸或拒绝移动。
- **撤销移动** 会保留每个窗口首次移动前的布局，连续集中多次也能回到原位。已关闭或已手动移到其他屏幕的窗口会被跳过。如果窗口被最小化或原屏幕断开，请展开窗口或重新连接屏幕，再执行 `window undo`。
- **跳过的窗口** 包括已最小化、隐藏、置顶、不可最小化、无边框全屏及工具窗口，也包括 Flow 自身的窗口。普通窗口化游戏可能被收起或移动，唤起 Flow 也可能让独占全屏游戏失去焦点。

插件提供中英文搜索结果，不注册全局快捷键，不通过网络发送窗口数据。

## 从源码构建

在 Windows 上安装 [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)。项目面向 `net9.0-windows10.0.19041.0`，使用 `Flow.Launcher.Plugin` 5.3.2，可独立编译，无需下载 Flow Launcher 主仓库。

```shell
git clone https://github.com/MysteriousmanA/Flow.Launcher.Plugin.MonitorManager.git
cd Flow.Launcher.Plugin.MonitorManager
dotnet build MonitorManager.sln -c Release
```

生成的插件文件位于 `src/bin/Release/net9.0-windows10.0.19041.0/`。按[安装步骤](#安装)复制四个插件文件和仓库根目录下的 `LICENSE`。

## 测试

完成 Release 构建后，运行单元测试。

```shell
dotnet test MonitorManager.sln -c Release --no-build
```

可选的原生窗口集成测试需要交互式 Windows 会话。测试会短暂显示屏幕选择器，并使用专用测试窗口验证收起、移动和恢复。移动测试至少需要两块屏幕。

```shell
dotnet test MonitorManager.sln -c Release --no-build --filter FullyQualifiedName~RealMonitor
```

## 许可证

本项目采用 [MIT 许可证](LICENSE)。
