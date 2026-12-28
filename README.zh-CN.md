# Monitor Manager 多屏窗口管理

[English](README.md) · [安装](#安装) · [命令](#命令) · [测试](#测试)

这是一个适用于 Windows 多显示器环境的 [Flow Launcher](https://github.com/Flow-Launcher/Flow.Launcher) 插件。它可以帮你处理两种常见场景。

- **只看一块屏幕的桌面。** 1 号屏玩游戏，2 号屏开着浏览器，3 号屏写代码。执行 `desk 2` 收起浏览器，再执行一次就能恢复。1、3 号屏上的窗口留在原位。
- **远控软件只能看到一块屏幕。** 如果远端只能看到 2 号屏，执行 `desk move 2` 把其他屏幕上符合条件的窗口移过来。用 Alt+Tab 切换重叠的窗口，断开远控前执行 `desk undo` 恢复原布局。

## 命令

唤起 Flow Launcher，输入命令，选中结果后按 Enter。建议先输入 `desk` 核对屏幕编号。插件使用 Windows 显示设备名末尾的数字，例如 `DISPLAY2` 对应 2 号屏。这个编号可能与 Windows 显示设置中的标号不同。

| 命令 | 作用 |
| --- | --- |
| `desk` | 列出屏幕编号和分辨率，鼠标所在屏幕排在第一位。 |
| `desk 2` | 显示 2 号屏的桌面，再执行一次恢复这次收起的窗口。 |
| `desk all` | 显示所有屏幕的桌面，跳过已用插件收起窗口的屏幕。 |
| `desk restore` | 恢复所有屏幕上由插件收起、仍处于最小化状态的窗口。 |
| `desk move` | 列出可用的目标屏幕，鼠标所在屏幕排在第一位。 |
| `desk move 2` | 把其他屏幕上符合条件的窗口移到 2 号屏，原本在 2 号屏的窗口保持不动。 |
| `desk undo` | 尽量恢复被移动窗口原来的屏幕、位置、大小和最大化状态。 |

**退出或重启 Flow 前记得恢复窗口。** 两类记录都只保存在内存中。如果先集中了窗口，又显示了桌面，先用 `desk restore` 展开窗口，再用 `desk undo` 把它们移回原位。

## 安装

在 Windows 上安装 [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)。项目面向 `net9.0-windows10.0.19041.0`，使用 `Flow.Launcher.Plugin` 5.3.2，可独立编译，无需下载 Flow Launcher 主仓库。

```shell
git clone https://github.com/MysteriousmanA/Flow.Launcher.Plugin.MonitorManager.git
cd Flow.Launcher.Plugin.MonitorManager
dotnet build MonitorManager.sln -c Release
```

1. 从系统托盘退出 Flow Launcher。
2. 根据安装方式创建插件目录。
   - 普通版使用 `%APPDATA%\FlowLauncher\Plugins\MonitorManager`。
   - 便携版在 `Flow.Launcher.exe` 所在目录下创建 `UserData\Plugins\MonitorManager`。
3. 从 `src/bin/Release/net9.0-windows10.0.19041.0/` 复制以下四个文件，直接放在插件目录中。

   ```text
   MonitorManager/
   ├── plugin.json
   ├── monitor.png
   ├── Flow.Launcher.Plugin.MonitorManager.dll
   └── Flow.Launcher.Plugin.MonitorManager.deps.json
   ```

4. 重新启动 Flow Launcher，输入 `desk`，确认能看到显示器列表。

卸载前先恢复窗口，退出 Flow Launcher，再移除 `MonitorManager` 插件目录。

## 窗口处理规则

- **显示桌面** 通过最小化普通顶层窗口实现。桌面壁纸和图标仍在原来的层级，新窗口也可以在目标屏幕上打开。跨屏窗口归属于与它重叠面积最大的屏幕，最小化时整个窗口都会收起。
- **集中窗口** 会尽量保留窗口在工作区内的相对位置和大小，放不下时尝试缩小。移动最大化窗口可能改变焦点或窗口前后顺序。部分程序会限制最小尺寸或拒绝移动。
- **撤销移动** 会保留每个窗口首次移动前的布局，连续集中多次也能回到原位。已关闭或已手动移到其他屏幕的窗口会被跳过。如果窗口被最小化或原屏幕断开，请展开窗口或重新连接屏幕，再执行 `desk undo`。
- **跳过的窗口** 包括已最小化、隐藏、置顶、不可最小化、无边框全屏及工具窗口，也包括 Flow 自身的窗口。普通窗口化游戏可能被收起或移动，唤起 Flow 也可能让独占全屏游戏失去焦点。

插件提供中英文搜索结果，不注册全局快捷键，不通过网络发送窗口数据。

## 测试

完成 Release 构建后，运行单元测试。

```shell
dotnet test MonitorManager.sln -c Release --no-build
```

可选的原生窗口集成测试需要交互式 Windows 会话。测试会在各屏幕上创建临时窗口，只对测试进程中已登记的窗口执行操作。移动测试至少需要两块屏幕。

```shell
dotnet test MonitorManager.sln -c Release --no-build --filter FullyQualifiedName~RealMonitor
```
