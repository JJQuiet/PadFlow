# PadFlow

[简体中文](README.md) · **English**

**Scroll, move the pointer normally, or move it faster with one finger on a Windows touchpad.**

Start anywhere on the touchpad. The direction you swipe first selects the action for that stroke. Lift your finger to choose a different action on the next stroke. Scroll while reading, use normal movement to target small buttons, and use fast movement to cross the screen with fewer swipes.

[Download the latest stable release for Windows x64](https://github.com/JJQuiet/PadFlow/releases/latest)

## One finger, three actions

| Action | Default starting direction | How to continue |
| --- | --- | --- |
| **Vertical scrolling** | Up or down, within 35° of vertical | Slide up or down to scroll. You can hold the pointer still during scrolling and release it when you lift your finger. |
| **Normal pointer movement** | Any remaining direction, such as a diagonal | Move the pointer with the standard Windows response for precise positioning. |
| **Fast pointer movement** | Left or right, within 18° of horizontal | Once activated, continue in any direction. Travel distance is adjustable and defaults to 1.7×. |

## Customize gesture angles

Open Settings from the **PadFlow** icon in the system tray. Select an action, then drag across the **360° direction dial** to assign it to an angle range. The right side is 0°, and angles increase clockwise. For example, assign a comfortable diagonal to fast movement and reserve a different direction for precise positioning.

The presets let you adjust the angles for vertical scrolling and horizontal fast movement. Applying a preset replaces the ranges you drew. You can also adjust scroll speed and direction, inertia after lifting your finger, the fast movement multiplier, and the areas at the top and bottom of a window where the touchpad only moves the pointer.

## Install

PadFlow requires Windows 11, a Precision Touchpad that exposes raw HID contact reports, and the **.NET 10 Windows Desktop Runtime (x64)**. Download the setup executable to install, or extract the portable ZIP and run the app. The installer supports in-place upgrades.

If ScrollStrip or PadGlide is running, quit it from the system tray to avoid handling the same input twice. On first launch, PadFlow tries to import existing ScrollStrip settings. It saves its own settings in `%APPDATA%\PadFlow\settings.json`.

Scrolling comes from [ScrollStrip's scrollable-targets-win11 branch](https://github.com/JJQuiet/ScrollStrip/tree/scrollable-targets-win11). Fast movement scales the pointer motion calculated by Windows, so your system pointer speed and acceleration settings still affect how far it moves.

## Build

On Windows x64, install the .NET 10 SDK and NSIS 3, then run:

```powershell
dotnet publish PadFlow.csproj -c Release -r win-x64 --self-contained false -p:UseAppHost=true -o publish
makensis /DPAYLOAD="$((Resolve-Path publish).Path)" /DOUTPUT="installer\PadFlow-win-x64-Setup.exe" installer\PadFlow.nsi
```

The installer uses the .NET Desktop Runtime installed on the target PC. GitHub Actions also builds the installer as a workflow artifact.

## Limitations

PadFlow has not been tested on every touchpad or monitor layout. The actual travel distance in fast mode depends on your Windows pointer settings. The app is unsigned.
