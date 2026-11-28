# PadFlow

Windows 11 精确式触摸板的单指滚动与光标延长移动工具。基于 [ScrollStrip](https://github.com/JJQuiet/ScrollStrip/tree/scrollable-targets-win11) 的触点解析、区域录入和滚动控制扩展，提供一个系统托盘程序。

## 使用

在设置页触摸板示意图上，把起手区域分别画成普通移动、竖向滚动或延长移动。需要按实际位置选区时，可用“录入实际起手位置”。滑动从对应区域开始才会进入该功能；同一根手指一直按着时，不会在滚动和延长移动之间切换。抬起后新的一次触摸会重新判断。

- 竖向滚动：沿竖向起手，允许设置偏角；保留 ScrollStrip 的目标窗口、顶部/底部排除区、惯性等设置。
- 延长移动：可以选任意方向，或指定八个方向之一作为启动方向。启动后可向所有方向延长移动；偏角与滚动的起手偏角共用。滑杆范围 1.0–5.0，默认 1.7。1.0 表示不额外补偿。
- 普通移动：Windows 原生触摸板移动。

延长移动读取 HID 触点相邻报告的位移，在 Windows 原生移动之外补偿光标距离。识别前保持原生移动；识别后按连续位移累积整数像素，跳过突变报告，并把光标限制在当前显示器。实际倍率仍会受到 Windows 原生指针加速度影响，建议从默认倍率试起并按设备调节。程序没有拦截或替代系统原生单指移动。

请退出原有 ScrollStrip 和 PadGlide 后再试，避免多个程序同时处理同一触摸板。首次启动会读取旧 ScrollStrip 设置作为初始布局，后续独立保存在 `%APPDATA%\PadFlow\settings.json`。原软件和设置不被修改。

## 构建

需要 Windows x64、.NET 10 SDK 和 NSIS 3。运行：

```powershell
dotnet publish PadFlow.csproj -c Release -r win-x64 --self-contained false -p:UseAppHost=true -o publish
makensis /DPAYLOAD="$((Resolve-Path publish).Path)" /DOUTPUT="installer\PadFlow-0.1.0-win-x64-Setup.exe" installer\PadFlow.nsi
```

安装包为 framework-dependent，运行机需要 .NET 10 Windows Desktop Runtime。GitHub Actions 工作流也能生成安装包作为 artifact。

## 限制

目前只接收支持 HID 原始触点报告的 Windows 精确式触摸板，尚未在所有硬件和多屏布局上实机验证。光标倍率是额外补偿而非固定的系统总倍率。项目不带代码签名。
