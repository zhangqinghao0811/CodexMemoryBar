# CodexMemoryBar

[简体中文](README.md) · **English**

Choose whether a new Codex chat can **use existing memories** and **contribute to future memories**. Set both switches in the Windows ChatGPT composer before sending your first message.

**[Download the latest MemoryBar.exe](https://github.com/zhangqinghao0811/CodexMemoryBar/releases/latest/download/MemoryBar.exe)** · [User guide](USAGE.md) · [Release notes](https://github.com/zhangqinghao0811/CodexMemoryBar/releases/latest)

<img src="docs/new-chat-en.png" width="350" alt="Use memories is on and Generate memories is off.">

## Quick start

Requires Windows x64, .NET Framework 4.8 and the Microsoft Store version of ChatGPT.

1. Open Codex in ChatGPT. Check that `/memories` is available in a new chat.
2. Save `MemoryBar.exe` in a permanent folder and double-click it once. **Start with ChatGPT** is on by default.
3. **For this chat**, click a switch in the composer. Right-click either switch to check both native settings. In existing chats the switches are read-only. Light blue means on, gray means off, and a question mark means unknown.
4. **For future chats**, click the two-switch icon in the Windows system tray. The third switch controls automatic startup.

<p>
  <img src="docs/tray-en-light.png" width="348" alt="Light tray menu with Use memories by default on, Generate memories by default off, and Start with ChatGPT on">
  <img src="docs/tray-en.png" width="348" alt="Dark tray menu with the same settings">
</p>

Starting with v1.2.0, the downloadable `MemoryBar.exe` includes multilingual composer switches. No compilation is needed. The composer and tray follow the Codex display language and support the same 66 locales. Automatic mode uses the Windows display language.

## Build from source

If you want to compile MemoryBar yourself, install the .NET SDK and the Windows SDK with .NET Framework 4.8 Tools. Quit any running copy from the tray, then open PowerShell in the repository root.

```powershell
./build.ps1
./MemoryBar.exe
```

The first run creates a per-user Windows scheduled task named `CodexMemoryBar`. See [Startup and removal](USAGE.md#startup-and-removal) before moving or uninstalling the app.

## A note from the developer

I’m an indie game developer, and I often switch between projects. Sometimes I want to pick up where I left off. Other times, I want a fresh start. I wrote CodexMemoryBar to make it easy to turn memory on or off when I start a new chat. I hope you find it useful, too.

I release my games under the name Three Steps Games. I love **making games with a twist**. If you’re curious about what I’ve been working on, come have a look at the [Three Steps Games website](https://www.threestepsgames.com/?lang=en). Thanks for your support!

## License

This project uses the source-available [MIT + No Capture 1.1 license](LICENSE). Read the full terms for exclusions and redistribution requirements.
