<p align="center">
  <img src="assets/banner.png" alt="PoE2 Guide Overlay: any build guide, over your game, one key away" width="100%">
</p>

<p align="center">
  <img alt="Windows 10 and 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-e8b25c?style=flat-square&labelColor=1a1614">
  <img alt="C# with WinForms" src="https://img.shields.io/badge/C%23-WinForms-e8b25c?style=flat-square&labelColor=1a1614">
  <img alt="No dependencies" src="https://img.shields.io/badge/dependencies-none-e8b25c?style=flat-square&labelColor=1a1614">
</p>

Follow a build guide without alt-tabbing out of **Path of Exile 2**. Save the guides you use, press a key, and the full page appears over your game. Press it again and you're back in Wraeclast, with the page exactly where you left it.

It works with any website, including Mobalytics, Maxroll, the wiki and YouTube.

## Features

| | |
|---|---|
| **One-key guide** | Show or hide the page over the game, with focus returned to the game when you hide it. |
| **Your browser, your extensions** | Guides open in your own Edge or Chrome profile, so your extensions and logins are already there. |
| **Build library** | Save, rename and switch between builds without leaving the game. |
| **Fits your screen** | Move, resize and fade the window. Its position is remembered. |
| **Custom hotkeys** | Change both shortcuts to whatever suits your keybinds. |
| **Hands off the game** | Never reads or changes the game, and never sends it input. |

<p align="center">
  <img src="assets/library.png" alt="The library window, with saved builds, hotkeys, opacity and browser choice" width="480">
</p>

## Get started

**1. Build it.** The C# compiler is already part of Windows, so there is nothing to install. Download or clone this repository, open PowerShell in its folder, and run:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

**2. Add a build.** Run `PoE2GuideOverlay.exe`, paste a guide link, click **Add**, then **Open guide**.

**3. Play.** Set the game to **Windowed Fullscreen** or **Windowed**, then use the hotkeys:

| Key | Action |
|---|---|
| <kbd>F9</kbd> | Show or hide the guide |
| <kbd>Shift</kbd> + <kbd>F9</kbd> | Open or close your library |

Click the game while the guide is open to keep playing with it still visible.

> [!WARNING]
> The game keeps running while you read. Open the guide somewhere safe.

## Choosing a browser

| Option | Extensions and logins | Good for |
|---|---|---|
| **My Edge** / **My Chrome** | Yes, everything in your normal profile | Most people. Your default browser is picked automatically. |
| **Separate clean profile** | No, starts empty | Keeping guides apart from your browsing |

With your own browser, the app only ever touches the guide window. Your other windows and tabs are left alone. Links that open a new tab go to your normal browser window, behind the game.

## Troubleshooting

<details>
<summary><b>The hotkey does nothing</b></summary>

Another program may be using that key. Open the library from the tray icon, click the hotkey box, and press a different key.
</details>

<details>
<summary><b>The guide doesn't appear over the game</b></summary>

Exclusive fullscreen hides other windows. Switch the game to Windowed Fullscreen.
</details>

<details>
<summary><b>How do I close the app?</b></summary>

Closing the library keeps it running in the system tray. Right-click the tray icon and choose **Exit**.
</details>

<details>
<summary><b>Where are my settings?</b></summary>

In `%LOCALAPPDATA%\PoE2GuideOverlay`. Delete that folder to start fresh.
</details>

## How it works

The app opens the guide as a normal browser window, keeps it above other windows, and shows or hides it when you press the hotkey. Pages load as the site serves them; the app doesn't scrape, copy or alter them. It doesn't read the game's memory, files or screen.

```
src/Program.cs    Library window, tray icon and hotkeys
src/Guide.cs      Opens, shows, hides and recovers the guide window
src/Settings.cs   Saved builds and preferences
src/Native.cs     Windows API calls
assets/           Icon, banner and the script that draws them
```

---

<sub>This product isn't affiliated with or endorsed by Grinding Gear Games in any way. Guide content belongs to its respective sites and authors.</sub>
