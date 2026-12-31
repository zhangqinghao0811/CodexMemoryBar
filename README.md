# CodexMemoryBar

**[下载最新版 / Download MemoryBar.exe](https://github.com/zhangqinghao0811/CodexMemoryBar/releases/latest/download/MemoryBar.exe)** · Windows x64 · .NET Framework 4.8 · [发布说明 / Release notes](https://github.com/zhangqinghao0811/CodexMemoryBar/releases/latest)

[中文使用指南](使用说明.md) · [English guide](USAGE.md) · [三步游戏 / Three Steps Games](https://www.threestepsgames.com/) · [MITNC-1.1](LICENSE)

在 Windows 版 ChatGPT 的 Codex 输入栏里，发出第一条消息前就能决定**这次聊天能否使用已有记忆，以及能否用来生成新记忆**。两项可以分开选。

Choose whether a new Codex chat can **use existing memories** and **contribute to future memories**. Set both switches in the Windows ChatGPT composer before sending your first message.

<img src="docs/new-chat.png" width="280" alt="使用记忆开启，生成记忆关闭 · Use memories on, generate memories off">

## 快速开始

1. 打开微软商店版 ChatGPT，进入 Codex，在新聊天里确认 `/memories` 可用。
2. 将下载的 `MemoryBar.exe` 放到固定目录，双击一次即可使用。首次运行默认开启「随 ChatGPT 启动」。
3. **只改这一次**，点击输入栏里的开关。右键点击任一开关可核对两项原生设置。已有聊天只能查看，浅蓝色表示开启，灰色表示关闭，问号表示未知。
4. **修改以后新聊天的默认值**，点击 Windows 托盘里的双开关图标。第三项可以随时关闭跟随启动。

## Quick start

1. Open Codex in the Microsoft Store version of ChatGPT. Check that `/memories` is available in a new chat.
2. Save `MemoryBar.exe` in a permanent folder and double-click it once. **Start with ChatGPT** is on by default.
3. **For this chat**, click a switch in the composer. Right-click either switch to check both native settings. In existing chats the switches are read-only. Light blue means on, gray means off, and a question mark means unknown.
4. **For future chats**, click the two-switch icon in the Windows system tray. The third switch controls automatic startup.

<p>
  <img src="docs/tray-zh-CN.png" width="284" alt="浅色中文托盘菜单，含两个记忆默认值和随 ChatGPT 启动">
  <img src="docs/tray-en.png" width="348" alt="English tray menu in dark mode with two memory defaults and Start with ChatGPT">
</p>

托盘菜单支持 66 个语言和地区选项。输入栏开关目前显示中文，原生面板识别支持中文和英文。

The tray supports 66 locales. Composer labels are currently in Chinese. MemoryBar recognizes the native panel in Chinese and English.

## 从源码构建 / Build from source

Windows x64 · .NET Framework 4.8 · .NET SDK · Windows SDK with .NET Framework 4.8 Tools

在仓库根目录打开 PowerShell。重新构建前请先从托盘退出旧版本。

Open PowerShell in the repository root. Quit any running copy from the tray before rebuilding.

```powershell
./build.ps1
./MemoryBar.exe
```

首次运行会创建当前用户的 Windows 计划任务 `CodexMemoryBar`。迁移或卸载前请看[跟随启动与卸载](使用说明.md#跟随启动与卸载)。

The first run creates a per-user Windows scheduled task named `CodexMemoryBar`. See [Startup and removal](USAGE.md#startup-and-removal) before moving or uninstalling the app.

## 作者的话 / A note from the developer

我是一名独立游戏开发者，经常在几个项目之间切换。有时我想接着上次的思路聊，有时又想从头开始。为了能在新聊天里随手开关记忆，我写了 CodexMemoryBar。希望这个小工具也能帮到你。

我用「三步游戏」这个名字发布自己的作品。我的想法很简单，就是**做些不一样的游戏**。如果你也喜欢独立游戏，欢迎来[三步游戏官网](https://www.threestepsgames.com/)逛逛。谢谢你的支持！

I’m an indie game developer, and I often switch between projects. Sometimes I want to pick up where I left off. Other times, I want a fresh start. I wrote CodexMemoryBar to make it easy to turn memory on or off when I start a new chat. I hope you find it useful, too.

I release my games under the name Three Steps Games. I love **making games with a twist**. If you’re curious about what I’ve been working on, come have a look at the [Three Steps Games website](https://www.threestepsgames.com/?lang=en). Thanks for your support!

## 许可 / License

本项目采用源码可见许可 [MIT + No Capture 1.1](LICENSE)，授权范围和再分发条件见许可全文。

This project uses the source-available [MIT + No Capture 1.1 license](LICENSE). Read the full terms for exclusions and redistribution requirements.
