<div align="center">

<img src="docs/logo.png" width="112" alt="DeskFolder icon">

# DeskFolder

**Keep your wallpaper clear. Your apps live in folders on the taskbar.**

[简体中文](README.md) · English

![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4)
![C# WPF](https://img.shields.io/badge/C%23-WPF-239120)
![version](https://img.shields.io/badge/version-1.1-E22E70)

<img src="docs/hero.en.gif" width="860" alt="Clicking a folder on the taskbar makes a frosted glass window pop out like a bubble">

</div>

## What it does

Desktop icons pile up until you can't see the wallpaper. DeskFolder sorts them into categories, and each category becomes a folder icon on your taskbar. Click one and a pane of frosted glass pops up with the apps inside. Double-click an app to open it, and the window closes itself.

**Your files never move.** DeskFolder only groups things. It doesn't move, rename or delete anything on your desktop. (The one exception is dropping the "- Shortcut" suffix, which you turn on yourself and which lists the files and asks first.)

## Features

| | |
|---|---|
| **Auto-sort** | New desktop shortcuts go to the right category based on their name and target. You can add your own rules |
| **Quick search** | Press `Ctrl + Alt + F` anywhere, type a few letters and press Enter. It finds any app on the PC, even ones you haven't put in a category |
| **Running apps in folders** | One switch leaves only folders on the taskbar. Running apps show up in their category with a small bar underneath, and a double-click switches to them. `Alt + Tab` still works |
| **Unread dots** | When a tucked-away app gets a message, a red dot lights up on its category, its icon and the tray icon |
| **Launch sets** | Save a few apps as a set, such as "Work day", and open them all with one double-click |
| **Category shortcuts** | `Ctrl + Alt + 1` to `9` open the matching category |
| **Frosted glass** | Set the density anywhere from 0% (fully clear) to 100% (solid) |
| **Animations** | Bubble, jelly, ripple, drawer, slide or zoom, at 50% to 200% speed. You can turn them off |
| **Icons** | Six styles, 41 symbols in 28 colors, or any hex code such as `#07C160`. App icons come in three sizes |
| **Batch tidying** | Drag a box, or use `Ctrl` and `Shift`, to move or remove several items at once. Removed items can be restored |
| **Hide desktop icons** | One switch leaves only the wallpaper. Switch back anytime |
| **Windows tweaks** | Hide shortcut arrows, hide the admin shield badge, and drop the "- Shortcut" suffix. Three switches, each one reversible |
| **Fix blank icons** | When taskbar or desktop icons turn into blank pages, clear Windows' damaged icon cache in one click |
| **Backup and restore** | Save categories, rules, icons and settings to one file and load it on another PC |
| **Update check** | Looks at the GitHub release page once a day and shows an update button when there's a new version. You can turn it off |
| **Two languages** | English and Simplified Chinese, switchable in Settings |

### Six icon styles

<img src="docs/styles.en.png" width="860" alt="Folder, flat, tile, circle, glass and line icon styles">

### Six animations

<img src="docs/animations.en.gif" width="860" alt="Bubble, jelly, ripple, drawer, slide and zoom animations">

### Glass density

<img src="docs/glass.en.png" width="860" alt="Glass density at 0%, 30% and 80%">

### Settings

<img src="docs/settings.en.png" width="860" alt="The Look and Behavior pages in Settings">

### Icon picker

<img src="docs/picker.en.png" width="860" alt="The icon picker with colors, a hex code box and symbols">

## Install

1. Download `DeskFolder.exe` from **Releases** and put it in a folder where it can stay. There's no installer. Settings are saved in a `data` folder next to it.
2. Run it and follow the three-step guide.
3. Open the icon folder, right-click each category icon and choose "Pin to taskbar". If you don't see it, click "Show more options" first.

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
| Open several apps at once | Click `⋯` → "New launch set", or select several apps, right-click and choose "Save as a launch set" |
| Update | When there's a new version, a blue update button appears in the popup and in Settings. Click it |

## Build it yourself

Install the [.NET SDK 8](https://dotnet.microsoft.com/download), then run:

```
dotnet build -c Release -o out
```

## Known limits

- The glass background is a snapshot taken when the window opens, so an animated wallpaper doesn't keep moving behind it. This doesn't apply at 0% density.
- "Keep running apps in folders" can only hide buttons of running apps. Apps you pinned to the taskbar yourself stay until you unpin them.
- Hiding arrows and shields applies to the whole PC, needs administrator permission, and shows after the taskbar restarts. Only the shield picture goes away; apps still ask for permission. If you plan to delete DeskFolder and want them back, turn the switches off first.
- Unread dots need "Keep running apps in folders" to be on, and the app has to flash its taskbar button for new messages.
- Pinned icons follow when you change a category icon or style. If one doesn't, unpin it and pin it again.

---

<div align="center"><sub>A personal project. App names and icons in the screenshots are made up for the demo.</sub></div>
