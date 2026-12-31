# CodexMemoryBar

**简体中文** · [English](README.en.md)

在 Windows 版 ChatGPT 的 Codex 输入栏里，发出第一条消息前就能决定**这次聊天能否使用已有记忆，以及能否用来生成新记忆**。两项可以分开选。

**[下载最新版 MemoryBar.exe](https://github.com/zhangqinghao0811/CodexMemoryBar/releases/latest/download/MemoryBar.exe)** · [使用指南](使用说明.md) · [发布说明](https://github.com/zhangqinghao0811/CodexMemoryBar/releases/latest)

<img src="docs/new-chat.png" width="280" alt="使用记忆开启，生成记忆关闭">

## 快速开始

需要 Windows x64、.NET Framework 4.8 和微软商店版 ChatGPT。

1. 打开 ChatGPT，进入 Codex，在新聊天里确认 `/memories` 可用。
2. 将下载的 `MemoryBar.exe` 放到固定目录，双击一次即可使用。首次运行默认开启「随 ChatGPT 启动」。
3. **设置本次聊天**时，点击输入栏里的开关。右键点击任一开关可核对两项原生设置。已有聊天只能查看，浅蓝色表示开启，灰色表示关闭，问号表示未知。
4. **设置新聊天的默认值**时，点击 Windows 托盘里的双开关图标。第三项可以随时关闭跟随启动。

<p>
  <img src="docs/tray-zh-CN.png" width="284" alt="浅色托盘菜单，默认使用记忆开启，默认生成记忆关闭，随 ChatGPT 启动开启">
  <img src="docs/tray-zh-CN-dark.png" width="284" alt="深色托盘菜单，开关状态与浅色示例相同">
</p>

从 v1.2.0 起，下载的 `MemoryBar.exe` 已包含多语言输入栏，无需自行编译。输入栏和托盘菜单都跟随 Codex 界面语言，支持 66 个语言和地区选项。自动模式跟随 Windows 显示语言。

## 从源码构建

如果想自行编译，请安装 .NET SDK 和包含 .NET Framework 4.8 Tools 的 Windows SDK。从托盘退出正在运行的旧版本，再在仓库根目录打开 PowerShell。

```powershell
./build.ps1
./MemoryBar.exe
```

首次运行会创建当前用户的 Windows 计划任务 `CodexMemoryBar`。迁移或卸载前请看[跟随启动与卸载](使用说明.md#跟随启动与卸载)。

## 作者的话

我是一名独立游戏开发者，经常在几个项目之间切换。有时我想接着上次的思路聊，有时又想从头开始。为了能在新聊天里随手开关记忆，我写了 CodexMemoryBar。希望这个小工具也能帮到你。

我用「三步游戏」这个名字发布自己的作品。我的想法很简单，就是**做些不一样的游戏**。如果你也喜欢独立游戏，欢迎来[三步游戏官网](https://www.threestepsgames.com/)逛逛。谢谢你的支持！

## 许可

本项目采用源码可见许可 [MIT + No Capture 1.1](LICENSE)，授权范围和再分发条件见许可全文。
