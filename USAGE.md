# CodexMemoryBar user guide

[简体中文](使用说明.md) · **English**

[Project overview](README.en.md) · [Three Steps Games](https://www.threestepsgames.com/?lang=en)

**Use the composer for one chat.** Use the Windows system tray to change the defaults for future chats.

## First run

1. On Windows x64, open Codex in the Microsoft Store version of ChatGPT. Enable local memory in the personalization settings. In a blank new chat, check that `/memories` opens the native panel, then close it.
2. [Download the latest MemoryBar.exe](https://github.com/zhangqinghao0811/CodexMemoryBar/releases/latest/download/MemoryBar.exe), save it in a permanent folder, and double-click it once. The app requires .NET Framework 4.8. To build it yourself, see the [build instructions](README.en.md#build-from-source).
3. Bring Codex to the foreground and open a new chat. Look for two switches between the permissions button and the model picker. **Start with ChatGPT** is enabled on first run. No separate installation script is needed.

## Choose settings for a new chat

<img src="docs/new-chat-en.png" width="350" alt="Use memories is on and Generate memories is off.">

In this example, Codex can use what it already knows about your project. This brainstorming session won’t be a source for new memories.

The composer and tray both follow the Codex display language and support the same 66 locales. After changing languages, bring Codex to the foreground. Switch labels and tooltips refresh automatically. Automatic mode uses the Windows display language, with English as the fallback. The v1.1.0 release has Chinese composer labels. [Build from the current source](README.en.md#build-from-source) for multilingual switches.

| What you want to do | Use memories (left) | Generate memories (right) |
| --- | --- | --- |
| Continue a project and allow new memories | On | On |
| Use existing preferences for a one-off discussion | On | Off |
| Start a fresh project and let Codex remember decisions later | Off | On |
| Ask an unrelated question with both options disabled | Off | Off |

**Use memories** lets the chat load existing memories. **Generate memories** lets the client consider this chat when creating memories later. The client decides whether to create any. Turning off a switch leaves existing memories and chat history intact.

- **Left-click** a switch before sending the first message. A dot on the right means on. A dot on the left means off.
- **Right-click** either switch to check both settings against the native panel. The initial display uses local defaults until the panel confirms the values.
- **The window briefly holds still.** Wait for the switches to update before typing. Both left-click and right-click use the native `/memories` panel. MemoryBar completes the command with Tab, checks the switches, and closes the panel. It never presses Enter to send a message.

To hide the command and panel, MemoryBar briefly holds one frame of the active ChatGPT window in memory. It releases the frame when the operation ends and never saves or uploads it. Switching windows, moving or resizing the window, or reaching the timeout removes the temporary frame. If the frame cannot be displayed, MemoryBar stops before typing the command. You can still use the native panel manually.

Set the switches before adding long text, attachments, or rich content. For short drafts, the tool checks the text in memory and moves the caret to the end. Changing windows, typing during the operation, or using an input method mid-composition can interrupt it. Check the end of the draft for a leftover `/memories` command before sending.

## Read an existing chat

| Composer example | How to read it |
| --- | --- |
| <img src="docs/read-only-en.png" width="328" alt="Use memories is light blue and Generate memories is gray."> | Light blue with the dot on the right means on. Gray with the dot on the left means off. Here, Use memories is on and Generate memories is off. Both switches are read-only. |
| <img src="docs/history-unknown-en.png" width="328" alt="The first switch has a question mark. The second is off."> | MemoryBar cannot confirm whether memories were loaded at the start. Generating memories is off. |

Hover over a switch to see the source of its state. Clicking in an existing chat never types a command or changes a setting. After the first message, MemoryBar checks the conversation ID against the visible title and retries if local records are still pending. **A question mark means unknown.** Each switch is checked independently. MemoryBar never substitutes today’s defaults.

## Set defaults for future chats

Click the <img src="docs/tray-icon.png" width="20" alt="blue and gray two-switch tray icon"> icon in the Windows notification area. If you can’t see it, expand **Show hidden icons** first.

<p>
  <img src="docs/tray-en-light.png" width="348" alt="Light tray menu with Use memories by default on, Generate memories by default off, and Start with ChatGPT on">
  <img src="docs/tray-en.png" width="348" alt="Dark tray menu with the same settings">
</p>

- The first two switches set defaults for future chats. Existing chats keep their settings. A choice already made in the current new chat takes priority.
- Click anywhere on a row or drag the dot right to enable and left to disable. The menu stays open for more changes. Use ↑ and ↓ to select a row, ← to turn it off, and → to turn it on. Press Esc or click outside to close.
- Reopen the menu to pick up the Codex theme, accent color, interface font size, and reduced motion preference. Light, dark, and system modes are supported. The system theme is used when appearance data is unavailable. Custom colors may vary.
- Reopen the tray menu after changing the Codex display language.

## Startup and removal

On first run, MemoryBar creates a Windows scheduled task named `CodexMemoryBar`. It runs with normal privileges in your signed-in session when Windows activates the ChatGPT app. It does not store a password or need a separate background watcher.

| Action | Result |
| --- | --- |
| Turn off **Start with ChatGPT** | The task is disabled. The current instance keeps running. Opening MemoryBar manually later preserves the off setting. |
| Turn it back on | If MemoryBar has exited, double-click `MemoryBar.exe` and turn on the third switch in the tray. |
| Select **Quit MemoryBar** | Only the current instance closes. If startup is enabled, the next ChatGPT activation launches MemoryBar again. |
| Exit ChatGPT completely | With the tray menu closed, MemoryBar exits in about ten seconds. Closing the last window may leave ChatGPT running in the tray. |

You can run MemoryBar once even while ChatGPT is closed. It registers the task, then exits after about ten seconds with the menu closed. Windows starts it again on the next ChatGPT activation.

**Before moving or uninstalling**, quit MemoryBar from the tray. In the original folder, open PowerShell. Use the first command to verify the executable path and the second to remove the task.

```powershell
./FollowGPT.ps1 Status
./FollowGPT.ps1 Remove
```

If you only have the executable, open **Task Scheduler Library** in Windows, verify the action path, and delete the matching `CodexMemoryBar` task. Then move or delete the executable. Removing the task resets the startup preference. The next run behaves like a first run. Uninstalling leaves your Codex memory defaults in place.

## Troubleshooting

| Symptom | What to try |
| --- | --- |
| The switches show icons or disappear | Bring Codex to the foreground and widen the window. Labels shorten first. If they still don’t fit, a book stands for Use memories and a pencil for Generate memories. Hover for the full name. The switches hide if even the icons won’t fit. |
| The memory panel can’t be found | Try `/memories` in a blank new chat. If an app update breaks detection, use the native panel directly. |
| New defaults haven’t taken effect | Right-click a switch in a blank new chat. If the client still has cached values, save your work and fully restart ChatGPT. |
| A setting failed to save | The switch returns to its previous position. Check file permissions, duplicate fields, or multiline strings. Retry after other programs finish writing. |
| The startup switch is unavailable | Check Task Scheduler and `./FollowGPT.ps1 Status`. MemoryBar leaves a same-name task untouched if the path, user, or trigger doesn’t match. |

<details>
<summary>Local data, compatibility, and testing</summary>

MemoryBar uses a transparent overlay and Windows UI Automation to operate the native panel. It leaves the app package intact, makes no network requests, does not use the clipboard, and does not save drafts. The following paths are relative to `CODEX_HOME`, which defaults to `%USERPROFILE%\.codex`.

| Local data | How MemoryBar uses it |
| --- | --- |
| `config.toml` | Reads `desktop.localeOverride` and the memory defaults. Changing either of the first two tray switches writes the corresponding `memories.use_memories` or `memories.generate_memories` value after checking for concurrent edits. |
| `.codex-global-state.sqlite` | Reads the current account’s appearance, accent colors, and most recently focused local conversation ID. |
| `state_5.sqlite` | Checks the conversation ID against the visible title. If the ID cannot be verified, only a unique title is accepted. |
| `logs_2.sqlite` | Reads only the two memory flags from recent `feedback_tags` records for the matching conversation ID. |
| `threads.memory_mode` and `sessions` | If a flag is missing, checks the stored generation mode or the opening memory injection marker. A missing marker cannot establish that a switch was off. |

The startup task listens for event 201 in `Microsoft-Windows-AppModel-Runtime/Admin` for `OpenAI.Codex_2p2nqsd0c76g0!App`. The client was tested with the Simplified Chinese UI in version 26.1218.14179.0. Updates may change the UI, app identity, or local data formats. Remote desktops and mixed-DPI monitors have limited test coverage.

- Run `./build.ps1 -Test`, then `./build/Tests.exe` to check composer layout, tooltips and native control names across 66 locales, plus configuration, history and exit decisions. Add `--startup` to create a uniquely named temporary task, test first run, opt-out persistence and re-enabling, then remove the task.
- Run `./build/Tests.exe --cover` to briefly show a test window and check frame stability and cleanup when raising, moving, deactivating, or timing out the window.
- Run `./build.ps1 -TrayTest`, then `./build/TrayTests.exe` to test appearance and localization. Add `--live` to test clicks, dragging, save failures, and dismissal in a test window. This moves the pointer briefly. Leave the mouse idle while it runs.
- Run `./build.ps1 -Probe` to build the desktop probe. Keep the target window in the foreground when the probe runs. `./build/Probe.exe history` reads an existing chat. Use other modes only in a blank test chat. Run the probe without arguments to check both settings. Use `cycle` to visit four combinations and attempt to restore them, or `draft` to test a short text draft.

</details>

## A note from the developer

I’m an indie game developer, and I often switch between projects. Sometimes I want to pick up where I left off. Other times, I want a fresh start. I wrote CodexMemoryBar to make it easy to turn memory on or off when I start a new chat. I hope you find it useful, too.

I release my games under the name Three Steps Games. I love **making games with a twist**. If you’re curious about what I’ve been working on, come have a look at the [Three Steps Games website](https://www.threestepsgames.com/?lang=en). Thanks for your support!

[Read the MITNC-1.1 license](LICENSE)
