# AgentBreak

**Take a video break while your coding agent works.** [简体中文](README.md) · [MIT license](LICENSE)

Send a task in Codex, DeepSeek Harness (DSH), or WorkBuddy. If the agent is still busy five seconds later, AgentBreak opens Douyin or Bilibili in a separate window. When the task finishes, it closes that window and tries to bring the relevant app back to the foreground.

<p align="center">
  <img src="assets/demo.gif" height="350" alt="Animation of a task starting, a video opening, and focus returning to Codex">
  <img src="preview.png" height="350" alt="AgentBreak settings in Simplified Chinese">
</p>

> **AI disclosure**
>
> I asked AI to help me figure out how to relax while I waited for it to finish working.
>
> I came up with the idea, chose the features, tested the app myself, and made the final calls. AI helped at every stage, from refining the requirements and designing the interface to writing code, running tests, fixing bugs, documenting the app, packaging it, and publishing the release. AI also produced the promo video and its voice-over.

## Get started

1. Download [**AgentBreak-v1.0.0-win-x64.zip**](https://github.com/wwydgq-web/AgentBreak/releases/download/v1.0.0/AgentBreak-v1.0.0-win-x64.zip) from [**Releases**](https://github.com/wwydgq-web/AgentBreak/releases/latest), extract the archive and run `AgentBreak.exe`. The app has a Simplified Chinese interface.
2. Select a site and click **试播** to test playback. Sign in to the site if needed, then close the test window manually.
3. Select your desktop apps and an opening delay of 0–60 seconds. Click **保存并收起** to save and keep the app in the system tray.
4. Start a new task and keep the agent in the foreground. Switching away before the delay expires skips the break. Switching away while the video is open prevents AgentBreak from taking focus back when the task ends.

Windows 10 or 11 x64, [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48), and the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) are required. The v1.0.0 binary is unsigned. A SHA-256 checksum for the ZIP is included with the release.

## Working with multiple agents

| Option | If WorkBuddy finishes first and Codex finishes last |
| --- | --- |
| 任一任务完成 · First to finish (default) | Return to WorkBuddy. The remaining tasks keep running without reopening the video. |
| 全部任务完成 · Wait for all | Keep the video open until Codex finishes, then return to Codex. |

Press **Alt + Shift + Q** to dismiss the video. Double-click the tray icon for settings, or right-click to pause, resume, dismiss the video, or quit. AgentBreak leaves playback and scrolling to you.

## Limitations and privacy

- Only new local desktop tasks are tracked. Browser chats and remote sessions are unsupported. A DSH approval request can bring you back early. Other prompts may go undetected.
- Focus returns to an application window. The selected chat tab stays unchanged. Windows can block a focus change. Client updates or delayed log writes can affect detection.
- AgentBreak reads incremental local session events in memory. It does not save or upload chat text. The [Chinese guide](README.md) lists the monitored directories. The video sites receive browser requests and handle sign-in under their own policies.
- Settings, bundled dependencies and a separate browser profile live in `%LOCALAPPDATA%\AgentBreak`. To uninstall, quit from the tray and remove the extracted folder. Remove the data folder only if you also want to clear settings and site logins.

## Build and test

Run these commands in PowerShell from the project root. The build downloads pinned WebView2 and Zstd packages from NuGet and verifies their SHA-256 hashes.

```powershell
.\build.ps1 -Test
.\packaging\package.ps1
```

The build produces `AgentBreak.exe` in the repository root. Packaging writes the ZIP and checksum to `dist`. If the main executable is running, use `.\build.ps1 -Stage -Test` to build a separate copy in `build`. The packaging script always reads the root executable.

The source code is licensed under [MIT](LICENSE). Third-party components retain their own licenses. Their notices ship with the binary. Please omit chat logs, cookies and credentials from bug reports.
