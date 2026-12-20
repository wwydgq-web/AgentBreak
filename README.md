# AgentBreak · 摸鱼搭子

**AI 负责干活，你负责享福。** [English](README.en.md) · [使用说明](packaging/使用说明.txt) · [MIT 许可](LICENSE)

给 Codex、DeepSeek Harness 或 WorkBuddy 发个任务。如果 5 秒后还没做完，摸鱼搭子就弹出一个独立的抖音或 B 站窗口。任务结束时，它会关掉视频，尝试把你带回刚刚完成任务的应用。

> 按下回车的那一刻，感觉就像进了带儿童游乐场的餐厅。AI 是去办正事的大人，我是被放进去玩的小孩。它忙完了，还记得来接我。

<p align="center">
  <img src="assets/demo.gif" height="350" alt="动画演示：发出任务、打开短视频、任务结束后切回工作窗口">
  <img src="preview.png" height="350" alt="AgentBreak 设置窗口，可选择平台、延迟秒数、返回方式和监听应用">
</p>

> **AI 全流程参与声明**
>
> 我请 AI 帮我解决一个问题——等它干活的时候，我怎么才能安心摸鱼？
>
> 我负责提创意、定功能、亲自试用和最后拍板。从梳理需求、设计界面、写代码、跑测试、修 bug，到写文档、打包和发布，AI 全程参与。连宣传片和配音也是 AI 做的。

## 下载与启动

在 [**Releases**](https://github.com/wwydgq-web/AgentBreak/releases/latest) 中下载 [**AgentBreak-v1.0.0-win-x64.zip**](https://github.com/wwydgq-web/AgentBreak/releases/download/v1.0.0/AgentBreak-v1.0.0-win-x64.zip)，全部解压后双击 `AgentBreak.exe`。GitHub 自动生成的 Source code 压缩包用于自行编译。

适用于 Windows 10 / 11 x64。需要 [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48) 和 [Microsoft Edge WebView2 运行时](https://developer.microsoft.com/microsoft-edge/webview2/)。v1.0.0 未做数字签名，发行页附有 ZIP 的 SHA-256 校验文件。

## 日常使用

1. 选择视频平台，设置延迟时间，打开需要监听的应用开关。第一次可点 **试播**，确认网页能打开，按需登录。手动关闭试播窗口，再点 **保存并收起**。
2. 在 Codex、DeepSeek Harness（DSH）或 WorkBuddy 桌面端发起新任务。默认等 5 秒，前台仍是有任务的客户端才弹出视频。等待时间可改为 0 到 60 秒。
3. 自己选视频、切换和暂停。只有一个休闲窗口，软件不会模拟翻页、点赞或其他操作。
4. 看视频时，任务结束会关闭这个独立窗口。双击托盘小鱼或再次运行 EXE 可以改设置。右击小鱼可暂停、恢复、收起视频或完全退出。

| 多任务选项 | 三个应用同时运行，DSH 先完成，WorkBuddy 最后完成 |
| --- | --- |
| 任一任务完成就返回（默认） | DSH 完成时关视频，切回 DSH。其余任务继续运行，本组不再弹窗。 |
| 全部任务完成再返回 | 前两个任务结束时保留视频。WorkBuddy 完成时关视频，切回 WorkBuddy。 |

- 按 **Alt + Shift + Q** 可快速收起视频。快捷键只在视频窗口存在时注册，若已被占用可使用窗口关闭按钮。手动关窗后，本组剩余任务不会重开视频。
- 等待时切到其他软件，本轮不弹视频。看视频过程中切走，任务结束只关视频，不抢回焦点。
- 返回目标是客户端窗口。同一个窗口有多个聊天标签时，应用内选中的对话保持原样。Windows 拒绝激活时会尝试闪烁任务栏或显示通知。
- 监听从启用后新开始的任务算起。快速结束、用户中止和异常结束都可能产生结束事件。识别到 DSH 的审批请求时会提前返回。其他客户端的所有审批、提问暂未覆盖。
- 切换监听来源、暂停或退出会清空计数。若客户端异常关闭导致遗漏结束事件，可在托盘暂停后恢复。只支持本地桌面客户端，远程环境和普通网页聊天未适配。

## 本地文件与兼容性

支持 Windows x64，使用系统 .NET Framework 4.8 和 Microsoft Edge WebView2。程序为 C# WinForms，启动时解包依赖，视频窗口打开时才初始化网页。不会添加开机启动项，不改三个客户端的配置。

使用 Windows 文件变更通知，按新增内容读取事件。只在内存中判断任务类型与窗口，不另存或上传会话正文。压缩的 DSH 记录在本机解压。程序启动时跳过已存在的历史任务。客户端版本更新、关闭本地记录或延迟写入会影响触发时机。

| 来源 | 监听目录 | 识别依据 |
| --- | --- | --- |
| Codex | `%USERPROFILE%\.codex\sessions`，也支持 `CODEX_HOME` 下的 sessions | 主会话的 task_started、task_complete、turn_aborted |
| DSH | `%USERPROFILE%\.dsh\sessions` | session.v4.jsonl.zstd 的 turn/start、turn/end 和 approval/asked |
| WorkBuddy | `%USERPROFILE%\.workbuddy\projects` 和 `%USERPROFILE%\.workbuddy\traces` | 桌面端主会话以 user 消息开始，以 acp-terminal-state 结束。兼容旧版 cli 的 span_start、trace_end |

WorkBuddy 的两个目录共用一个开关。已验证 5.12.3 的 `WorkBuddy-app.exe` 窗口和项目会话记录。子任务目录、标题生成和工具调用不会触发弹窗，助手的中间回复也不会提前关窗。

设置、第三方许可、组件和独立网页缓存放在 `%LOCALAPPDATA%\AgentBreak`。首次登录与日常浏览器分开，登录状态由网站管理。完全卸载时先右击小鱼退出，再删除 EXE。若无需保留登录和设置，也可移除上述 AgentBreak 数据目录。

## 从源码构建

在项目根目录打开 PowerShell。首次构建会下载并校验依赖。

```powershell
.\build.ps1 -Test
.\packaging\package.ps1
```

这会生成 `AgentBreak.exe`，运行测试，然后在 `dist` 下生成 ZIP 和校验文件。打包脚本始终读取项目根目录的 EXE。

### 代码与测试

- `src/Events.cs` 负责三种事件格式。新增客户端可在这里接入，再到 `src/Tasks.cs` 增加窗口匹配并扩展设置项。
- `src/Tasks.cs` 和 `src/Desk.cs` 负责并发规则、窗口选择和托盘。
- `src/Panel.cs`、`src/Viewer.cs` 和 `src/Runtime.cs` 分别负责设置、独立网页和启动。
- `src/Artwork.cs`、`src/UiKit.cs` 和 `src/TrayMenu.cs` 负责矢量插画、控件绘制和托盘菜单。
- `build.ps1` 使用本机 .NET Framework 编译器，初次构建从 NuGet 获取固定版本的 WebView2 和 Zstd，并校验 SHA-256。构建前先退出运行中的程序。
- 在项目目录打开 PowerShell，运行 `.\build.ps1 -Test` 编译并做离线测试。测试数据在临时目录生成。
- 保持旧版运行时可用 `.\build.ps1 -Stage -Test` 将新版编译到 `build\AgentBreak.exe`，并在 `build` 目录生成设置窗口和托盘菜单的截图。
- 运行 `.\build\isolated\Tests.exe --screen` 可检查真实窗口的绘制效果。测试会短暂显示独立设置窗口，检查首次打开、切换选项、重复刷新和最小化恢复后的画面。截图位于 `build\screen-*.png`，不会修改正式程序的设置。
- 可选运行 `.\build\isolated\Tests.exe --samples --desktop --online`。三个开关分别用于本机近期事件样本回放、模拟三窗口前台切换、在临时独立配置中静音打开两个网站。前台测试会短暂改变窗口焦点，不会向 Agent 发送任务。
- WorkBuddy 运行中且最近一次本地项目会话已结束时，运行 `.\build\isolated\Tests.exe --workbuddy`，可只读回放该会话并检查当前桌面窗口匹配。

## 许可与隐私

项目源码采用 [MIT 许可](LICENSE)。WebView2、Zstd 等第三方组件保留各自许可，发行包内附原文。视频平台会按各自的规则处理访问和登录数据，详见[免责声明与隐私说明](packaging/免责声明.txt)。

反馈问题时，请注明客户端版本、延迟秒数、前台应用和复现步骤。请勿上传原始会话、登录信息或浏览器缓存。
