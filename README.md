# App Grid

App Grid is an open-source Windows launcher. Press your shortcut or click the taskbar icon, then type to search or hover over a category. Its shortcuts appear in a panel above the grid, which stays centered just above the taskbar on your primary display.

**[Download the Windows x64 installer](https://github.com/ceLLro/AppGrid/releases/latest/download/AppGrid-Setup-x64.exe)** · [Release notes](https://github.com/ceLLro/AppGrid/releases/latest) · [SHA-256](https://github.com/ceLLro/AppGrid/releases/latest/download/AppGrid-Setup-x64.exe.sha256) · [Build from source](#build-from-source)

<p align="center">
  <img src="docs/launcher.png" width="448" alt="App Grid showing an open Everyday category, a favorites bar and eight example categories">
</p>

## Install or update

**Requirements** — Windows 10 version 2004 or later, or Windows 11, on x64 with .NET Framework 4.8 or later.

1. Download **AppGrid-Setup-x64.exe** from [GitHub Releases](https://github.com/ceLLro/AppGrid/releases/latest). The installer is unsigned and installs for your Windows account.
2. If App Grid is running, choose **Options → Quit App Grid** first. Run the installer, then open **App Grid** from Start.
3. Give the first scan a moment. Right-click App Grid in Start and choose **Pin to taskbar** for quick access.

**Upgrading from 1.4 or earlier?** Save your shortcut once after installing 1.5. Earlier versions kept it in memory only. Your existing layout carries over.

<details>
<summary>Verify the download</summary>

Run this in PowerShell from the download folder. Compare the result with the checksum on the same release.

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\AppGrid-Setup-x64.exe
```

</details>

## Set a shortcut and start with Windows

1. Open **Options → General → Set shortcut**.
2. Tap either Windows key, click **Use Windows key**, or press a combination such as **Ctrl+Space**. Select **Save**.
3. To restore the shortcut automatically at sign-in, turn on **Start with Windows** and select **Save changes**. App Grid starts quietly in the background.

Startup is off by default. If you leave it off, your saved shortcut becomes active when you open App Grid. **Set shortcut → Turn off** disables it across restarts.

When you map **Win**, releasing it on its own opens App Grid with search ready. Combinations such as **Win+E** still work, and **Ctrl+Esc** opens Start. App Grid pauses the shortcut in detected games and full-screen apps. Some windowed games may go undetected.

<details>
<summary>See the shortcut and General settings</summary>

![Choose a Windows key tap or a Ctrl or Alt shortcut](docs/windows-key.png)

![General settings for hover, size, app discovery, shortcuts and startup](docs/options.png)

</details>

## Organize the grid

| To do this | Use this action |
| --- | --- |
| Move an app | Drag it from a category or search result onto another category. |
| Change the order | Drag a category or app onto the position you want. Hold near an edge to scroll. |
| Add a favorite | Drag an app onto the star bar, or click the star beside a search result. |
| Reorder or remove favorites | Drag icons along the bar. Drag an icon out to unpin it while keeping it in its category. |
| Sort favorites | Select **A–Z** to keep new and existing pins alphabetized. Select it again to restore your custom order. Dragging a pin to a new position switches to manual order. |
| Sort one category | Right-click an app and choose **Arrange → Sort category A–Z**. |
| Rename, move or hide an app | Right-click it in the grid, favorites or search results. Hiding an app leaves the original shortcut on disk. |
| Create a category | Open **Options → Categories → New category**. Set a name, color and optional keywords for automatic sorting. |
| Add a program manually | Click **+** above an open category, then **Add app**. You can also drop EXE, LNK or URL files onto the app list. |
| Restore or repair an app | In **Options → Apps**, filter by **Hidden apps**, **Available apps** or **Missing apps**. Use **Locate app** to repair a missing link. |

Drops save immediately. Press **Esc** during a drag to cancel, or use the undo arrow to reverse the last change while the grid stays open. Changes in Options use **Save changes** or **Ctrl+S**. The shortcut dialog saves independently.

## Keyboard controls

| Key | Action |
| --- | --- |
| Type or **Ctrl+F** | Search by name, original name, initials or category. Try `vsc` for Visual Studio Code. |
| **↑** / **↓**, then **Enter** | Select and launch a search result. |
| **Ctrl+D** | Toggle the selected search result in favorites. |
| **Shift+F10** or **Menu** | Open actions for the focused app or selected result. |
| **Ctrl+1** through **Ctrl+8** | Open one of the first eight categories. |
| **Page Up** / **Page Down** | Cycle through categories. |
| **Backspace** or mouse Back | Return from an open category to the grid. |
| **Esc** | Clear the search first, or dismiss the launcher. |
| **Ctrl+Z** | Undo the last grid change outside search. |
| **Ctrl+,** | Open Options. |

## Discovery and local settings

App Grid checks Start menu and desktop shortcuts, packaged Windows apps, and installed Steam games across local libraries. It uses your category keywords first and preserves manual placements. Standalone desktop executables appear in **Available apps** for review. Choose **Options → General → Scan now** to check immediately.

In **General**, you can change hover and close delays, grid size and app counts. **Keep App Grid ready** keeps the launcher and icon cache in memory between opens. **Quit App Grid** exits the launcher and shortcut helper while preserving your preferences.

<details>
<summary>Storage, startup and keyboard handling</summary>

- The layout and backup live in `%LOCALAPPDATA%\App Grid\Popup`. Older Start Menu Groups setups keep their existing Popup directory. Uninstalling leaves the layout in place. Layout files may contain personal paths.
- The shortcut is stored under `HKCU\Software\ceLLro\App Grid`. Enabling startup adds an **App Grid** value to `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` with the `--startup` argument. Turning off startup or uninstalling that copy removes its entry.
- The helper registers Ctrl and Alt shortcuts with Windows. While the shortcut dialog is active or Win is mapped, a local keyboard hook distinguishes a Windows key tap from a combination. It tracks the Windows key state and whether another key was used. It never logs or transmits keystrokes.

</details>

## Build from source

Use Git, Windows PowerShell 5.1 or PowerShell 7, and .NET Framework 4.8 or later on Windows x64. The build uses the framework C# compiler and WPF assemblies. There are no NuGet dependencies.

```powershell
git clone https://github.com/ceLLro/AppGrid.git
Set-Location AppGrid
.\Build.ps1 -Test
& '.\App Grid.exe'
```

Keep `App Grid.exe` and `Grid Shortcut.exe` together. Quit any running copy before testing another build. To open the editor directly, run `& '.\App Grid.exe' --options`.

### Build and test the installer

Install [Inno Setup 7](https://jrsoftware.org/inno-setup/downloads) and adjust the compiler path below to match your installation.

```powershell
$compiler = 'C:\Tools\Inno Setup 7\ISCC.exe'
.\Build.ps1 -Test -Setup -Compiler $compiler
.\tests\SetupCheck.ps1 -Compiler $compiler
```

The installer is written to `dist\AppGrid-Setup-x64.exe`. The setup check extracts a separate test build and compares the binaries and license without registering an installation or launching the app.

## Contributing

Browse the [source](src), [tests](tests) and [installer script](installer/AppGrid.iss). Please run `.\Build.ps1 -Test` before submitting changes. When [reporting a problem](https://github.com/ceLLro/AppGrid/issues), include your Windows version and steps to reproduce it using sample data.

App Grid is available under the [MIT license](LICENSE). Third-party app icons shown in the example belong to their respective owners.
