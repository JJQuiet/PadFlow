# PadFlow

**简体中文** · [English](README.en.md)

**一根手指，在 Windows 触摸板上完成竖向滚动、标准光标移动和快速光标移动。**

手指放在触摸板任意位置，用起手方向选择功能，同一划里保持该功能，抬手后再选。阅读网页时可以顺手上下滚动，需要点小按钮时用标准移动，要去屏幕远端时用快速移动，少划几次触摸板。

[下载 Windows x64 正式版](https://github.com/JJQuiet/PadFlow/releases/latest)

## 一根手指怎么用

| 你想做什么 | 默认怎么起手 | 接下来怎么滑 |
| --- | --- | --- |
| **竖向滚动** | 朝上或朝下，允许偏离竖直 ±35° | 继续上下滑动页面。可在滚动时固定光标，抬手后释放 |
| **标准光标移动** | 沿其余方向起手，例如斜向 | 按 Windows 原生手感移动，方便精细定位 |
| **快速光标移动** | 朝左或朝右，允许偏离水平 ±18° | 触发后可转向任意方向。移动距离可调，默认 1.7× |

## 自定义起手角度

点击系统托盘的 **PadFlow** 图标打开设置。先选「滚动」「延长」或「普通移动」，再在 **360° 方向圆盘**上拖出想分配的角度范围。右侧是 0°，顺时针增加。比如可以把常用的斜向起手设成快速移动，给习惯的精细移动方向留出单独的扇区。

也可以用快捷预设分别调整上下滚动和左右延长的容许偏角。应用预设会替换手绘的角度范围。设置里还可调竖滚速度、滚动方向、抬手惯性、快速移动的距离倍率，以及窗口顶部和底部仅移动光标的区域。

## 安装

需要 Windows 11、支持 HID 原始触点报告的精确式触摸板，以及 **.NET 10 Windows Desktop Runtime（x64）**。在发布页下载 `Setup.exe` 安装，或下载 `Portable.zip` 解压运行。安装包支持覆盖升级。

如果还在运行 ScrollStrip 或 PadGlide，请先从托盘退出它们，避免重复处理触摸板输入。首次启动会尝试读取旧 ScrollStrip 设置，之后 PadFlow 将自己的设置保存在 `%APPDATA%\PadFlow\settings.json`。

滚动实现源自 [ScrollStrip 的 scrollable-targets-win11 分支](https://github.com/JJQuiet/ScrollStrip/tree/scrollable-targets-win11)。快速移动以 Windows 计算出的光标位移为基础进行补偿，保留系统速度和加速度带来的手感。

## 构建

需要 Windows x64、.NET 10 SDK 和 NSIS 3。运行：

```powershell
dotnet publish PadFlow.csproj -c Release -r win-x64 --self-contained false -p:UseAppHost=true -o publish
makensis /DPAYLOAD="$((Resolve-Path publish).Path)" /DOUTPUT="installer\PadFlow-win-x64-Setup.exe" installer\PadFlow.nsi
```

安装包为 framework-dependent，运行机需要 .NET 10 Windows Desktop Runtime。GitHub Actions 工作流也能生成安装包作为 artifact。

## 限制

目前只接收支持 HID 原始触点报告的 Windows 精确式触摸板，尚未在所有硬件和多屏布局上实机验证。快速移动的实际距离会随 Windows 指针设置变化。项目不带代码签名。
