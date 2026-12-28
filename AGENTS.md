## 项目命令执行

- 本项目及其子目录中的所有命令和脚本一律通过 Fastsh MCP 执行。单条命令用 `mcp__fastsh__run`，多条命令用 `mcp__fastsh__run_batch`，长时间运行的进程用 `mcp__fastsh__session`。
- 禁止直接或间接调用 PowerShell，包括 `powershell.exe`、`pwsh.exe`、PowerShell cmdlet 和 `.ps1` 脚本。即使默认终端是 PowerShell，也必须使用 Fastsh MCP。
- Fastsh MCP 不可用或无法执行所需命令时，报告具体阻碍，禁止回退到 PowerShell。

## GIT版本管理与RTK 输出压缩

- 所有命令仍通过 Fastsh MCP 执行。
- 对 RTK 支持的外部命令，优先添加 `rtk` 前缀，减少冗余输出和上下文 Token 消耗。
- 推荐使用：
  - `rtk git status`、`rtk git diff`、`rtk git log`
  - `rtk cargo test`、`rtk cargo clippy`
  - `rtk npm test`、`rtk pytest`
- Fastsh 原生内置命令（`rg`、`fd`、`cat`、`ls`、`slice`、`outline` 等）直接执行，不添加 `rtk` 前缀。
- 需要完整原始输出、精确解析、管道处理或排查复杂错误时，直接执行原始命令。
- RTK 不可用或不支持时，通过 Fastsh MCP 执行原始命令，不得因此中断开发任务。
- 每完成一次更新提交一次代码修改

## 模型与思考强度
- 本项目在开发过程中，子代理与主进程应该始终保持一致的模型与思考强度，禁止降级。
## 每次代码更新后部署到本机

每次完成插件代码、运行资源或插件清单修改后，都要构建、测试、部署并验证本机运行的最新版，保持 Flow Launcher 运行，方便用户直接体验。即使版本号未变也要更新。仅修改文档或开发规范时无需重启。以下操作仍须遵守 Fastsh MCP 规则。

### 本机位置

- 本机使用源码构建的 Flow Launcher，程序路径为 `D:\Programming\Flow.Launcher\Output\Release\Flow.Launcher.exe`。启动时将工作目录设为该程序所在目录。
- 用户数据根目录为 `%APPDATA%\FlowLauncher`，当前对应 `C:\Users\HG\AppData\Roaming\FlowLauncher`。下列路径均相对此目录。
- 插件安装目录为 `Plugins\MonitorManager`，插件 ID 为 `815C8D88B57C4034B47274988BAA887E`，默认关键词为 `window`。
- 配置文件为 `Settings\Settings.json`，启动日志位于 `Logs\<Flow 版本>\`，按修改时间查找本次启动日志。备份放在 `Backups\MonitorManager-<时间戳>\`，不要放进插件扫描目录。

### 更新与验证

1. 运行 `rtk dotnet build MonitorManager.sln -c Release` 和 `rtk dotnet test MonitorManager.sln -c Release --no-build`。读取 `src/plugin.json` 的 Version，执行 `python scripts/package.py v<版本号>`，使用本次生成的 `artifacts/MonitorManager-<版本号>.zip`。构建、测试或打包失败时先修复，保留本机可用版本。
2. 核对实际进程路径、插件 ID 和安装目录。备份现有插件及设置。重启前提示用户内存中的窗口恢复和撤销记录会丢失。通过正常关闭流程退出目标实例，等待其保存设置并完全退出，再备份退出后写入的最新设置。不要强杀进程或自动移动用户窗口。
3. 将新包文件更新到插件安装目录，确保 `plugin.json` 直接位于该目录下。按插件 ID 核对 `PluginSettings.Plugins` 中的版本记录，必要时仅同步该插件的 Version。保留用户的关键词、启用状态、捷径和其他设置。涉及命令变化时核对下方捷径，并同步中英文 README。
4. 通过 `mcp__fastsh__session` 从上述 Release 目录启动 `./Flow.Launcher.exe`。确认进程持续运行、本次启动日志中 Monitor Manager 初始化成功、进程加载了预期目录下的 DLL，且安装文件与本次包内容一致。核对配置和捷径已保留。不能仅凭版本号或文件复制成功判断部署完成。
5. 部署失败时排查并重试。若无法恢复正常运行，回滚本次部署修改，重新启动原可用版本，说明阻碍和实际运行状态。完成后报告本机版本、测试及加载验证结果，按项目要求提交代码。不要将本机配置、日志或备份提交到仓库。

### 本机查询捷径

捷径存放在 `CustomShortcuts`，按完整输入匹配。以下为已配置的双屏映射。新增时检查其他插件关键词和用户捷径冲突，不覆盖用户自定义项。

| 简写 | 展开命令 |
| --- | --- |
| `wh`、`wh1`、`wh2` | `window hide`、`window hide 1`、`window hide 2` |
| `wm`、`wm1`、`wm2` | `window move`、`window move 1`、`window move 2` |
| `wm12`、`wm21` | `window move 1 2`、`window move 2 1` |
| `ws`、`ws1`、`ws2` | `window send`、`window send 1`、`window send 2` |
| `wx`、`wx12`、`wx21` | `window swap`、`window swap 1 2`、`window swap 2 1` |
| `wr`、`wu`、`wres` | `window restore`、`window undo`、`window rescue` |
