# 巡巡 XunXun

巡巡是一只 Windows 桌宠，首次启动时是一只橘猫。平时它在桌面散步、追着鼠标旁的毛线球跑。有 AI 任务待审批、等你回答或已经完成时，它会停在原地牵起红气球，把提醒显示在身旁。通过巡巡启动并绑定的终端，可以从提醒一键切回。

![巡巡的审批、提问和完成气泡](preview/xunxun-preview.png)

[快速开始](#快速开始) · [并行窗口与提醒](#并行窗口与提醒) · [任务提醒](#任务提醒) · [桌面互动](#桌面互动) · [每日简报](#每日简报) · [排查与自测](#排查与自测)

## 快速开始

巡巡是 Windows x64 的 .NET 9 WPF 单文件程序，当前 EXE 约 7.07 MB。运行前请安装 [.NET 9 桌面运行时](https://dotnet.microsoft.com/download/dotnet/9.0)。

- 已有 ZIP 时，先把 `XunXun.exe` 解压到常用目录，再双击运行。
- 从源码构建时，请在 Windows 上安装 .NET 9 SDK，再执行下面的命令。编译后打开 `release\XunXun.exe`。覆盖构建前，可以通过右键菜单的 **退出巡巡** 关闭正在使用的 EXE。
- 升级时，退出旧版后将新版 EXE 放回原目录，保留同目录的 `t3-projects.json`。巡巡会继续读取原有城市、订阅和任务收件箱。

```powershell
git clone https://github.com/xiaoaf45/xunxun-desktop-pet.git
cd xunxun-desktop-pet
dotnet publish .\src\XunXun.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -o .\release
```

## 并行窗口与提醒

任务收件箱、每日简报、订阅设置、生活提醒设置和启动助手可以同时打开。新窗口会优先摆在有空位的地方，也可以拖动标题栏调整位置。

任务、天气、简报和生活提醒都优先显示在巡巡身旁，靠近屏幕边缘时会换到有空间的一侧。弹窗出现后，巡巡停步牵起红气球。喝水、天气等提醒会先播放各自的专属动作。最后一条提醒收起后，巡巡恢复原来的活动。趴下陪伴或小睡时只显示气泡，巡巡继续卧着。

- **同时来多条**时，最多显示 5 条，空间有限时分列排列。每条从首次显示起独立倒计时 **10 秒**。
- **处理或收起**时，可直接点任务按钮或右上角的 **关闭**。只会收起对应的一条。错过的任务可以从托盘的 **任务收件箱** 找回。
- **暂时安静**时，右键勾选 **免打扰** 即可隐藏提醒气泡。

[五条同屏提醒示例](preview/xunxun-reminders.png) · [新版功能窗口](preview/xunxun-windows.png)

## 任务提醒

| 来源 | 结构化提问 | 待审批 | 完成 | 返回入口 |
| --- | --- | --- | --- | --- |
| Claude Code | `AskUserQuestion` 和 MCP 结构化提问 | 工具权限请求 | 本轮回复结束 | 已绑定的终端窗口 |
| Codex CLI | — | 工具权限请求 | 本轮回复结束 | 已绑定的终端窗口 |
| T3 Code | — | — | 主会话及后台工作结束 | 优先在桌面端打开对应会话 |

气泡收起后，可以在 **任务收件箱** 找回最近 100 条任务记录。待审批和待回答排在已完成记录前面。

### 接入 Claude Code 和 Codex CLI

1. 安装对应的 CLI 后启动巡巡。它会检查已安装工具是否需要注册或迁移提醒 Hook。
2. 在窗口中勾选工具并点击 **注册所选 Hook**。稍后也可以从右键菜单的 **设置任务提醒** 打开注册界面。
3. 重开 CLI 会话。Codex 还需在 `/hooks` 中审查并信任巡巡的 Hook。

注册会合并巡巡自己的条目，每个事件保留一条巡巡 Hook。其他 Hook 会保留，修改前的文件会备份在原配置目录。Claude Code 的 Hook 使用明文 PowerShell 命令。两种 Hook 都通过当前 Windows 用户和会话的命名管道发送事件类型、会话标识、项目目录末级名称和窗口绑定信息。完成提醒对应 `Stop` 事件，即本轮回复结束。 [Claude Code Hooks](https://code.claude.com/docs/en/hooks) · [Codex Hooks](https://learn.chatgpt.com/docs/hooks)

### 从巡巡启动并绑定终端

双击巡巡，或右键选择 **启动 Claude / Codex**。选择工具和项目目录后，巡巡会打开独立的 PowerShell 窗口，并优先由 Windows Terminal 显示。最近 12 个项目目录可以从下拉列表重选。

Hook 接入后，点击 **切到任务窗口** 或收件箱里的 **回到工作区**，即可返回对应会话。CLI 退出时，巡巡启动的 PowerShell 随之退出，Windows Terminal 按其终端配置处理窗口。

**无需审批** 默认关闭，只在当次勾选时生效。Claude Code 使用 `--permission-mode bypassPermissions`，Codex CLI 使用 `--ask-for-approval never` 并沿用工具当前的沙箱权限。

### 接入 T3 Code

确保能运行 `t3` CLI。在 `XunXun.exe` 同目录建立 `t3-projects.json`，将下面的值换成实际项目 ID，再重启巡巡。

```json
[
  "00000000-0000-0000-0000-000000000001"
]
```

用 `t3 thread list --json --project <项目 ID>` 可以检查 CLI 是否能读取该项目。巡巡启动时先记录现有状态，之后只提醒新完成的主会话。**回到 T3 Code** 优先使用 `t3code://` 打开对应会话，Windows 找不到桌面协议或无法启动时会打开会话网页。

<details>
<summary>手动配置 Hook 和绑定终端</summary>

从仓库根目录生成配置样例，输出在 `adapters/examples/`，并引用指定 EXE 的绝对路径。

```powershell
.\adapters\New-HookExamples.ps1 -Executable .\release\XunXun.exe
```

- **Claude Code**。从目标终端运行 `.\adapters\Start-Harness.ps1 -Provider claude`，脚本会用 `--settings` 加载样例。样例需要支持 `shell: powershell` 的 Claude Code 版本。
- **Codex CLI**。将样例 `codex-hooks.json` 合并进受信任项目的 `.codex/hooks.json`，再从目标终端运行 `.\adapters\Start-Harness.ps1 -Provider codex`，在 `/hooks` 中审查并信任。

手动脚本记录的是窗口。多个 Windows Terminal 标签页共用同一窗口时，切回后需自行选中相应标签页。

</details>

## 桌面互动

首次启动默认显示橘猫。右键巡巡或托盘图标，选择 **切换形象 → 星际兔 / 橘猫**。巡巡会记住上次选择。两种形象都能跨屏漫游、追鼠标、绕过桌面图标，也能缩小后穿过图标密集区。

| 怎么玩 | 橘猫的反应 |
| --- | --- |
| 在附近移动鼠标，再把距离拉开 | 橘猫先转眼再转头，距离拉开时加速，靠近后放慢。追逐期间，巡巡窗口内可见球形光标。在桌面或其他应用中，毛线球跟在指针旁，点击仍落到下方窗口。 |
| 单击头部，或在头上来回轻抚 | 出现摸头手套，橘猫闭眼蹭手并冒出爱心。 |
| 点站立橘猫的前爪，或等它伸爪后再点 | 触发击掌，光标会随爪子抬起。经过脸部也会完成击掌，主动移动鼠标即可脱开。 |
| 按住或拖动 | 橘猫扬眉张嘴、摆动四肢。松手后恢复漫游。 |
| 在互动栏选择喂食或抛球 | 零食送到嘴边后，橘猫会咀嚼、舔嘴。抛球时，它会用前爪扑球。 |
| 选择小睡，再选择叫醒 | 橘猫坐下、打哈欠，最后蜷起尾巴，把头枕在前爪上。 |

星际兔使用矢量绘制。橘猫的大部分动作由 Blender 模型预渲染，小睡沿用旧版三张原始动作帧。构建和运行巡巡直接使用仓库内的图集。开发新形象可实现 `PetAppearance`，加入内置形象列表并提供击掌接触点。[形象接口](src/PetAppearance.cs) · [橘猫模型与渲染脚本](art/tabby) · [原版睡姿](art/tabby/rest-poses.png) · [桌宠互动预览](preview/xunxun-play.png)

**趴下陪伴。** 把鼠标移到橘猫身上，点击互动栏的 **趴下**，或把它拖到窗口边缘松手。最大化窗口和屏幕工作区的边缘也能触发。橘猫会收起后爪、把尾巴卷到身侧，再把下巴靠到前爪上。整段动作共 16 帧，约 1.05 秒。趴稳后，它会看向鼠标、眨眼，偶尔舔爪。把鼠标在脸旁稍停再移开，可以引它起身追逐。收到提醒时它会继续趴着，点击 **起来** 可恢复漫游。

![橘猫收起后爪、卷尾趴下，再抬眼看向鼠标](preview/tabby-settle.webp)

**纸箱躲猫猫。** 右键巡巡或托盘图标，选择「躲猫猫」。等两只纸箱换位，点箱子猜巡巡躲在哪儿。猜错时留意另一边的尾巴，猜中它会探头抬爪。点「退出」可提前结束；有提醒弹出时，游戏会自动收起。[陪伴功能计划](docs/companion-plan.md)

### 喝水和起身提醒

从右键菜单打开 **喝水和起身提醒**。默认每 45 分钟提醒喝水、每 60 分钟提醒起身，可分别开关和调整。锁屏或连续 5 分钟没有键鼠操作时暂停计时，回来后继续。

到点时巡巡会抱起水杯或伸懒腰。可点 **完成**、**10 分钟后** 或 **今天跳过**。气泡 10 秒后自动收起，默认 10 分钟后再提醒一次。

## 每日简报

从右键菜单打开 **每日简报**，可以手动 **刷新**。在 **订阅设置** 里打开 **出门天气** 并选择城市，每天按电脑本地时间 11:50 检查。资讯简报可独立开启推送，默认时间为 08:30。

| 栏目 | 内容 |
| --- | --- |
| 出门天气 | 根据所选城市午后到晚间的逐小时预报提醒。预报有雨或降水概率达到 50% 时，巡巡撑伞提醒带伞。最低温 ≤15 °C 时提醒带外套，最高温 ≥35 °C 时提醒防晒和补水。多项建议合在一个气泡里。 |
| 工具正式版 | Claude Code 和 Codex 的最新正式版。首次自动检查记录当前版本，后续发现新正式版才计入推送。 |
| GitHub 主题 Top 3 | 所选主题近 7 个 UTC 日新建的仓库，按累计星标排序，最多展示三个。 |
| 中文 AI 资讯 | 从 OpenAI 中文、量子位和雷峰网 AI 栏目筛选近 7 天的中文报道，最多展示 3 条。弹窗直接显示首篇标题，点击 **读这篇原文** 即可阅读。 |
| 今日任务小结 | 可单独开启，默认 18:00。在本机统计收件箱当天保留的完成记录、当前待审批和待回答数量，可打开收件箱。 |

要看资讯，打开 **每日简报 → 刷新**。订阅设置里的关键词匹配中文标题和摘要，可以填「模型，智能体」，也可以留空看最新报道。开启 **每天推送简报** 和 **中文 AI 资讯** 后，巡巡会在设定时间检查。没有匹配的新文章或来源暂时不可用时，30 分钟后重试资讯栏目。如果当天的其他栏目已送达，可另补一次中文资讯。已送达的文章会去重。

锁屏、空闲、免打扰或提醒区已满时，弹窗顺延。天气正常时不弹窗。逐小时预报不可用时，日预报仍可在简报里查看。[数据入口与测试记录](docs/briefing-plan.md)

## 排查与自测

### 常见情况

| 情况 | 检查方法 |
| --- | --- |
| Claude Code 没有提醒 | 检查桌宠与 CLI 是否在同一 Windows 用户和会话下运行，核对配置目录，重开 CLI。 |
| Codex 没有提醒 | 在 `/hooks` 中确认巡巡条目已受信任，再重开会话。 |
| 有提醒但显示未绑定窗口 | 通过 **启动 Claude / Codex** 或手动脚本打开新的终端会话。 |
| T3 Code 没有提醒 | 检查 `t3-projects.json` 是否与 EXE 同目录，并用 CLI 验证项目 ID。 |
| 简报缺少天气或其他栏目 | 在 **订阅设置** 确认城市和栏目，再点 **刷新**，可在简报里查看失败状态和缓存时间。 |
| 旧 Hook 指向压缩包临时目录 | 把新版 EXE 解压到固定目录，再从 **设置任务提醒** 完成一次迁移。 |

### 本机文件

| 内容 | 默认位置 |
| --- | --- |
| Claude Code 用户配置 | `%USERPROFILE%\.claude\settings.json`，可由 `CLAUDE_CONFIG_DIR` 指定目录 |
| Codex CLI 用户 Hook | `%USERPROFILE%\.codex\hooks.json`，可由 `CODEX_HOME` 指定目录 |
| 巡巡的 Hook 接收程序 | `%LOCALAPPDATA%\XunXun\HookRelay\XunXun.exe` |
| 巡巡的项目历史、收件箱、生活提醒和订阅 | `%LOCALAPPDATA%\XunXun` |
| T3 Code 项目清单 | 与 `XunXun.exe` 同目录的 `t3-projects.json` |

### 构建自测

源码位于 [src/](src)，手动接入脚本位于 [adapters/](adapters)，动作和提醒预览位于 [preview/](preview)。

```powershell
$testDir = Join-Path (Get-Location).Path 'src\obj\xunxun-self-test'
$result = Start-Process -FilePath .\release\XunXun.exe -ArgumentList @(
    '--self-test', ('"{0}"' -f $testDir)
) -Wait -PassThru
Get-Content -LiteralPath (Join-Path $testDir 'self-test.txt') -Encoding UTF8
if ($result.ExitCode -ne 0) { throw '巡巡自测失败。' }
```

自测覆盖 Hook 注册和事件转发、T3 完成与链接、收件箱、生活提醒、五条提醒的布局、11:50 天气规则、简报调度、桌面图标避让及跨屏路线。双屏和 Windows 前台切换的实机检查状态会写在报告里。

## 许可证

本项目采用 [MIT 许可证](LICENSE)。
