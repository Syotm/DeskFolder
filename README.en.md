<div align="center">

<img src="docs/logo.png" width="112" alt="DeskFolder icon">

# DeskFolder

**Keep your wallpaper clear. Your apps live in folders on the taskbar.**

[简体中文](README.md) · English

![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4)
![C# WPF](https://img.shields.io/badge/C%23-WPF-239120)
![version](https://img.shields.io/badge/version-1.0-E22E70)

<img src="docs/hero.en.gif" width="860" alt="Clicking a folder on the taskbar makes a frosted glass window pop out like a bubble">

</div>

## What it does

Desktop icons pile up until you can't see the wallpaper. DeskFolder sorts them into categories, and each category becomes a folder icon on your taskbar. Click one and a pane of frosted glass pops up with the apps inside. Double-click an app to open it, and the window closes itself.

**Your files never move.** DeskFolder only groups things. It doesn't move, rename or delete anything on your desktop.

## Features

| | |
|---|---|
| **Auto-sort** | New desktop shortcuts go to the right category based on their name and target. You can add your own rules |
| **Quick search** | Press `Ctrl + Alt + F` anywhere, type a few letters and press Enter. Pinyin initials work too |
| **Running apps in folders** | One switch leaves only folders on the taskbar. Running apps show up in their category with a small bar underneath, and a double-click switches to them. `Alt + Tab` still works |
| **Frosted glass** | Set the density anywhere from 0% (fully clear) to 100% (solid) |
| **Animations** | Bubble, jelly, ripple, drawer, slide or zoom, at 50% to 200% speed. You can turn them off |
| **Icon library** | 41 symbols in 28 colors, or type any hex code such as `#07C160` |
| **Batch tidying** | Drag a box, or use `Ctrl` and `Shift`, to move or remove several items at once. Removed items can be restored |
| **Hide desktop icons** | One switch leaves only the wallpaper. Switch back anytime |
| **Fix blank icons** | When taskbar or desktop icons turn into blank pages, clear Windows' damaged icon cache in one click |
| **Two languages** | English and Simplified Chinese, switchable in Settings |

### Six animations

<img src="docs/animations.en.gif" width="860" alt="Bubble, jelly, ripple, drawer, slide and zoom animations">

### Glass density

<img src="docs/glass.en.png" width="860" alt="Glass density at 0%, 30% and 80%">

### Settings and icons

<img src="docs/settings.en.png" width="860" alt="The Settings window and the icon picker">

## Install

1. Download `DeskFolder.exe` from **Releases** and put it in a folder where it can stay. There's no installer. Settings are saved in a `data` folder next to it.
2. Run it. In Settings, click "Open icon folder".
3. Right-click each category icon and choose "Pin to taskbar". If you don't see it, click "Show more options" first.

You need Windows 10 or 11 with .NET Framework 4.8, which is already part of current Windows versions.

## How to

| To do this | Do this |
|---|---|
| Open a category | Click its folder on the taskbar |
| Open an app | Double-click it, or select it and press Enter |
| Switch to a running app | Double-click an icon with a bar. If it has several windows, right-click to pick one |
| Add something | Drag it into the window, or click `⋯` at the top right |
| Keep the window open | Click the pin at the top right |
| Change an app's icon, name or category | Right-click it |
| Change a category's icon or color | Click the category in Settings |
| Update | Put the new `DeskFolder.exe` in a folder named `新版` next to the old one. A blue update button appears in the popup and in Settings |

## Build it yourself

Install the [.NET SDK 8](https://dotnet.microsoft.com/download), then run:

```
dotnet build -c Release -o out
```

## Known limits

- The glass background is a snapshot taken when the window opens, so an animated wallpaper doesn't keep moving behind it. This doesn't apply at 0% density.
- "Keep running apps in folders" can only hide buttons of running apps. Apps you pinned to the taskbar yourself stay until you unpin them.
- With that switch on, you won't see taskbar flashing for new messages. Windows notifications aren't affected.
- After you change a category icon, the pinned one may not update right away. Unpin it and pin it again.

---

<div align="center"><sub>A personal project. App names and icons in the screenshots are made up for the demo.</sub></div>
