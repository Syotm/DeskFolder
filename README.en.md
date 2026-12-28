<div align="center">

<img src="docs/logo.png" width="112" alt="DeskFolder icon">

# DeskFolder

**Keep your wallpaper clear. Your apps live in folders on the taskbar.**

[简体中文](README.md) · English

![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4)
![C# WPF](https://img.shields.io/badge/C%23-WPF-239120)
![version](https://img.shields.io/badge/version-2.1-E22E70)

<img src="docs/hero.en.gif" width="860" alt="Clicking the taskbar button makes a frosted glass window pop out like a bubble. The highlight slides between categories like jelly">

</div>

## What it does

Desktop icons pile up until you can't see the wallpaper. DeskFolder sorts them into categories behind a single button on your taskbar. Click it and a pane of frosted glass pops up, with your categories in a row at the bottom. Hover over one to see its apps. Double-click an app to open it, and the window closes itself. You can also give any category its own taskbar icon.

**Your files never move.** DeskFolder only groups things. It doesn't move, rename or delete anything on your desktop. (The one exception is dropping the "- Shortcut" suffix, which you turn on yourself and which lists the files and asks first.)

## Getting started

| Goal | How |
|---|---|
| Use one taskbar button | Settings → Categories → Open icon folder. Right-click DeskFolder and choose Pin to taskbar |
| Limit the window height | Settings → Look → Rows to show. Everything is shown by default |
| Click to switch categories | Turn off Switch categories on hover under Behavior. `Ctrl+Tab` also works |
| Save work and gaming layouts | Settings → Categories → Workspaces → Save as. Switch from the tray or the folder's `⋯` menu |
| Move items | Drag a selection onto the category strip that appears at the top. Right-click empty space to add files or folders |
| Undo | Clear the search box and press `Ctrl+Z` or use `⋯ → Undo organization`. You can undo one organization change in this session |
| Open and switch faster | Enable single-click and wheel switching under Behavior. Use the header if the list scrolls |
| Size each folder per display | Open it on that display and choose `⋯ → Layout on this display`. Set columns and visible rows |
| Personalize the popup | Under Look, choose theme, spacing, hidden labels and minimal mode. Low-density glass adapts text to background brightness |
| Search | Press `Ctrl+Alt+F` for running and recent items. Try `weixin`, `wx`, `vsc` or Documents. Right-click a saved item to add an alias |
| Keep taskbar buttons | Under Behavior, enter comma-separated executable names in Always keep taskbar buttons |
| Order a launch set | Edit members, use the arrows to reorder and choose a delay of 0–60000 ms between launches |
| Fix a broken path | Under Upkeep, scan for broken links and choose a replacement file or folder |

Workspaces share categories and items. Snapshots store category order, item positions, per-monitor grids, theme, spacing, icon size, glass density and selected behavior preferences. Added items survive a switch. Deleted items stay deleted. Save again to update a snapshot.

### Upgrade and recovery

Export a `.deskfolder` backup under Upkeep before upgrading. The first save in the new format retains `data/config.xml.v1`. Three rotating copies protect the configuration. Exported archives include current settings, icons and shortcut copies. Install the apps and transfer original documents separately. New-format imports remap known Windows folders when the original path is missing and the new target exists. The previous data directory stays in `data.old` after a successful restore. Archives contain personal paths, so share them only between trusted devices.

## Features

| | |
|---|---|
| **One button** | Every category in one window. Hover over the row at the bottom and the highlight slides over like jelly. You can also drag an app onto a category to move it there |
| **Auto-sort** | New desktop shortcuts go to the right category based on their name and target. You can add your own rules |
| **Quick search** | Press `Ctrl + Alt + F` anywhere, type a few letters and press Enter. Search saved items, common folders and Start menu apps |
| **Running apps in folders** | One switch leaves only folders on the taskbar. Running apps show up in their category with a small bar underneath, and a double-click switches to them. `Alt + Tab` still works |
| **Unread dots** | When a tucked-away app gets a message, a red dot lights up on its category, its icon and the tray icon |
| **Launch sets** | Save a few apps as a set, such as "Work day", and open them all with one double-click |
| **Category shortcuts** | `Ctrl + Alt + 1` to `9` open the matching category |
| **Frosted glass** | Set the density anywhere from 0% (fully clear) to 100% (solid) |
| **Animations** | Bubble, jelly, ripple, drawer, slide or zoom, at 50% to 200% speed. You can turn them off |
| **Main button icon** | Pick one of ten designs, choose from the icon library, or use your own image |
| **Icons** | Six styles, 41 symbols in 28 colors, or any hex code such as `#07C160`. App icons come in three sizes |
| **Batch tidying** | Drag a box, or use `Ctrl` and `Shift`, to move or remove several items at once. Removed items can be restored |
| **Hide desktop icons** | One switch leaves only the wallpaper. Switch back anytime |
| **Windows tweaks** | Hide shortcut arrows, hide the admin shield badge, and drop the "- Shortcut" suffix. Existing settings are preserved. Confirmed file renames are permanent |
| **Fix blank icons** | When taskbar or desktop icons turn into blank pages, clear Windows' damaged icon cache in one click |
| **Backup and restore** | Save categories, rules, icons and settings to one file and load it on another PC |
| **Update check** | Looks at the GitHub release page once a day. When there's a new version, the gear gets a blue dot and the update button appears at the bottom left of Settings. You can turn it off |
| **Two languages** | English and Simplified Chinese, switchable in Settings |

### Ten icons for the main button

<img src="docs/logos.png" width="860" alt="The ten icons you can choose for the main button">

### Six icon styles

<img src="docs/styles.en.png" width="860" alt="Folder, flat, tile, circle, glass and line icon styles">

### Six animations

<img src="docs/animations.en.gif" width="860" alt="Bubble, jelly, ripple, drawer, slide and zoom animations">

### Glass density

<img src="docs/glass.en.png" width="860" alt="Glass density at 0%, 30% and 80%">

### Settings

<img src="docs/settings.en.png" width="860" alt="The Categories and Look pages in Settings">

### Icon picker

<img src="docs/picker.en.png" width="860" alt="The icon picker with colors, a hex code box and symbols">

## Install

1. Download `DeskFolder.exe` from **Releases** and put it in a folder where it can stay. There's no installer. Settings are saved in a `data` folder next to it.
2. Run it and follow the three-step guide.
3. Open the icon folder, right-click "DeskFolder" and choose "Pin to taskbar". If you don't see it, click "Show more options" first. That button opens every category. To give a category its own icon, pin that one too.

You need Windows 10 or 11 with .NET Framework 4.8, which is already part of current Windows versions.

## How to

| To do this | Do this |
|---|---|
| Open the window | Click the taskbar button. Click again to close it |
| Switch category | Hover over the row at the bottom, or press `Ctrl+Tab` |
| Open an app | Double-click it, or select it and press Enter |
| Switch to a running app | Double-click an icon with a bar. If it has several windows, right-click to pick one |
| Add something | Drag it into the window, or click `⋯` at the top right |
| Keep the window open | Click the pin at the top right |
| Change an app's icon, name or category | Right-click it |
| Change a category's icon or color | Click the category in Settings |
| Open several apps at once | Click `⋯` → "New launch set", or select several apps, right-click and choose "Save as a launch set" |
| Update | When there's a new version, the gear at the bottom right gets a blue dot. Open Settings and click the update button at the bottom left |

## Build it yourself

Install the [.NET SDK 8](https://dotnet.microsoft.com/download), then run:

```
dotnet build -c Release -o out
```

## Regression tests

On Windows, build with `dotnet build tests/DeskFolder.Tests.csproj -c Release` and run `./tests/Run.ps1`. Tests print the isolated directory containing rendered previews. Pass `-Sample` with a v1 configuration path to check migration on a copy.

The offline pinyin index uses the first kMandarin reading from [Unicode 16.0 Unihan](https://www.unicode.org/Public/16.0.0/ucd/Unihan.zip), without tones and with v for ü. Use aliases for alternate readings. The [Unicode license](Unicode-LICENSE.txt) is embedded.

## Known limits

- The glass background is a snapshot taken when the window opens, so an animated wallpaper doesn't keep moving behind it. This doesn't apply at 0% density.
- "Keep running apps in folders" can only hide buttons of running apps. Apps you pinned to the taskbar yourself stay until you unpin them.
- Hiding arrows and shields applies to the whole PC, needs administrator permission, and shows after the taskbar restarts. Only the shield picture goes away; apps still ask for permission. If you plan to delete DeskFolder and want them back, turn the switches off first.
- Unread dots need "Keep running apps in folders" to be on, and the app has to flash its taskbar button for new messages.
- Pinned icons follow when you change a category icon or style. If one doesn't, unpin it and pin it again.

---

<div align="center"><sub>A personal project. App names and icons in the screenshots are made up for the demo.</sub></div>
