# 栗子 · RedPanda Cursor

> **65 KB 单文件、零外部依赖的开源 Windows 桌面小熊猫指针伙伴 — 拨球、追球、读懂系统光标变换动作，兼容剪映与专业剪辑软件。**

[![下载 Windows 64 位版](https://img.shields.io/badge/下载-Windows%2064位%20(65%20KB)-7A3B24.svg)](https://github.com/852753951ldh-png/lizi-cursor/releases/latest)
[![在线交互展示页](https://img.shields.io/badge/官网-滚轮动效展示页-11100F.svg)](https://852753951ldh-png.github.io/lizi-cursor/)
[![协议: MIT](https://img.shields.io/badge/协议-MIT-D96B27.svg)](LICENSE)

<p align="center">
  <img src="docs/assets/preview.png" alt="栗子动作预览：拨球、追球、抱球、小睡" width="100%">
</p>

<p align="center">
  <img src="docs/assets/gestures.png" alt="栗子系统光标换姿：抱工字、左右拉伸、上下推拉、斜向缩放、双爪搬移" width="100%">
</p>

---

## 核心特色

- **灵动毛线球交互**
  - 默认指针是与栗子同色的毛线球，**球心黑点即精准点击位置**。
  - 慢慢移动：栗子轻拨毛线球；快速移动：奔跑追球；按住慢拖：双爪抱球；停下来后：再轻拨几下，最后抱着球蜷缩打盹。
  - 支持 **深栗色** 与 **亮橙色** 两套外观，毛线球颜色自动同步切换。
- **读懂系统光标，自然切换动作**
  - 快速扫过文字或按钮时不突兀变姿；在 **工字光标（`I`）** 稍停时，双前爪抱住光标。
  - **横向 / 纵向双箭头** → 顺着箭头推拉；**斜向箭头** → 斜拉；**四向箭头** → 搬移；按住拖动时收紧前爪。
  - 光标与点击热区始终由原软件精准掌控，不干扰日常办公。
- **专为剪辑与设计软件优化**
  - 在 **剪映、CapCut、Premiere Pro、After Effects、DaVinci Resolve** 中遇到专用工具光标或拖动时，保留原软件指针，栗子继续优雅跟随。
- **仅 65 KB · 零外部依赖 · 双进程安全守护**
  - Windows 版仅由单个 C# 源码文件（`src/windows/Panda.cs`，1,044 行）通过系统自带 `.NET Framework 4.0` 编译而成，无需任何第三方运行库。
  - 双进程架构：主进程绘制，守护进程负责退出时自动恢复系统箭头。

---

## 仓库结构

```text
lizi-cursor/
├── src/
│   ├── windows/
│   │   ├── Panda.cs          # Windows 版完整源码（单文件 C# / WinForms + GDI+）
│   │   ├── build.ps1         # Windows 一键编译脚本（调用系统自带 csc.exe）
│   │   ├── Chestnut.ico      # 应用与托盘图标
│   │   └── 使用说明.txt       # 随包附带使用说明
│   └── macos/
│       ├── Chestnut.c        # macOS 实验版源码（纯 C 调用 AppKit / ObjC Runtime）
│       └── Frames.cs         # 帧图导出辅助脚本
├── docs/
│   ├── index.html            # 滚轮驱动交互展示页（GitHub Pages）
│   └── assets/               # 实机动作与光标换姿预览图
├── LICENSE                   # MIT 开源协议
└── SECURITY.md               # 安全说明
```

---

## 快捷键与托盘控制（Windows）

| 操作 | 说明 |
| --- | --- |
| `Ctrl + Alt + F9` | 精细操作模式：隐藏栗子并恢复系统指针，再按一次返回 |
| `Ctrl + Alt + F10` | 暂停或继续 |
| 右键托盘小熊猫图标 | 开关「跟随光标变换动作」、切换指针、切换深栗/亮橙外观、正常退出 |

> 提示：设置仅对本次运行生效；请通过托盘右键正常退出。如强制结束双进程导致指针未恢复，在 Windows「鼠标属性」中重新应用原指针方案即可。

---

## 直接下载

1. 前往 **[Releases 最新发布页](https://github.com/852753951ldh-png/lizi-cursor/releases/latest)** 下载 `栗子-Windows-64位.zip`。
2. 解压后双击 **`RedPanda.exe`** 即可体验。
3. 在线展示页：https://852753951ldh-png.github.io/lizi-cursor/

---

## 从源码编译

### Windows（无需安装 Visual Studio 或 .NET SDK）

Windows 10 / 11 系统自带 `.NET Framework 4.0` 编译器 `csc.exe`，打开 PowerShell 执行：

```powershell
cd src/windows
.\build.ps1
```

编译完成后会在当前目录生成仅 **65 KB** 的 `RedPanda.exe`。

### macOS（实验版）

`src/macos/Chestnut.c` 为纯 C + AppKit 运行时实现，可使用 `xcrun clang` 编译并搭配 `Frames.cs` 导出的帧图资源打包为 `.app`。

---

## 协议与安全

- 本项目全部源码、展示页与文档采用 [MIT License](LICENSE) 开源。
- Release 页附带 `RedPanda.exe` 的 `SHA-256` 校验值供核验；详见 [SECURITY.md](SECURITY.md)。
