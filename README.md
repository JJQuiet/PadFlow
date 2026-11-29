# PadFlow

Windows 11 精确式触摸板的单指滚动与光标延长移动工具。基于 [ScrollStrip](https://github.com/JJQuiet/ScrollStrip/tree/scrollable-targets-win11) 的触点解析、区域录入和滚动控制扩展，提供一个系统托盘程序。

## 使用

在触摸板任意位置单指起手。手指移动一小段后，PadFlow 根据起手方向选择功能，保持到抬手。

- 上下起手：竖向滚动，默认允许偏离竖直 ±35°。
- 左右起手：延长移动，默认允许偏离水平 ±18°。触发后可以向任意方向移动，移动距离默认 1.7。
- 其余方向起手：Windows 原生光标移动。

在圆盘中选择滚动、延长或普通移动，按住拖动直接绘制任意角度区间。0° 指向右方，顺时针增加到 359°。拖动时显示起点、终点和覆盖度数，每一度都独立保存。上下与左右偏角提供快捷预设，应用预设会覆盖手动画的范围。旧版里保存的滚动速度、惯性、移动距离等设置会继续使用。安装包会自动关闭安装目录中正在运行的 PadFlow，再覆盖升级。

延长移动在 Windows 计算好原生光标落点后，按倍率生成替代移动事件，因此系统触摸板速度和加速度也会作用于移动距离。识别前保持原生移动；识别后按连续位移累积整数像素，跳过突变报告，并把光标限制在当前显示器。实际倍率仍会受到 Windows 原生指针加速度影响，建议从默认倍率试起并按设备调节。程序没有拦截或替代系统原生单指移动。

请退出原有 ScrollStrip 和 PadGlide 后再试，避免多个程序同时处理同一触摸板。首次启动会读取旧 ScrollStrip 设置作为初始布局，后续独立保存在 `%APPDATA%\PadFlow\settings.json`。原软件和设置不被修改。

## 构建

需要 Windows x64、.NET 10 SDK 和 NSIS 3。运行：

```powershell
dotnet publish PadFlow.csproj -c Release -r win-x64 --self-contained false -p:UseAppHost=true -o publish
makensis /DPAYLOAD="$((Resolve-Path publish).Path)" /DOUTPUT="installer\PadFlow-0.4.2-win-x64-Setup.exe" installer\PadFlow.nsi
```

安装包为 framework-dependent，运行机需要 .NET 10 Windows Desktop Runtime。GitHub Actions 工作流也能生成安装包作为 artifact。

## 限制

目前只接收支持 HID 原始触点报告的 Windows 精确式触摸板，尚未在所有硬件和多屏布局上实机验证。光标倍率是额外补偿而非固定的系统总倍率。项目不带代码签名。
