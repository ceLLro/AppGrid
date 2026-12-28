# App Grid

A small, open-source Windows launcher for people who prefer a few familiar categories to a long list of apps. Open it from the taskbar, hover over a category, and launch an app from the panel above it.

[Download the Windows x64 installer](https://github.com/ceLLro/AppGrid/raw/refs/heads/main/downloads/AppGrid-Setup-x64.exe) · [MIT license](LICENSE) · [Report an issue](https://github.com/ceLLro/AppGrid/issues)

## New in 1.5

The grid opens at the bottom center of the primary display, just above the taskbar. Opening a category expands the panel upward without moving the grid.

To make your shortcut available after a restart, open **Options → General**.

1. Select **Set shortcut**, choose a Windows key tap or a Ctrl or Alt combination, then select **Save**.
2. Switch on **Start with Windows** and select **Save changes**.

App Grid starts quietly when you sign in and restores your shortcut. Startup is off by default. If you leave it off, your saved shortcut becomes active when you open App Grid manually. **Turn off** in the shortcut dialog stays in effect across restarts.

If you're upgrading from 1.4, save your shortcut once in the new version. Earlier versions kept it in memory only.

### Windows key

Open **Options → General → Set shortcut**. Tap either Windows key or click **Use Windows key**, select **Save**, then close Options.

- Tap **Win** to open App Grid with search ready. The grid opens when you release the key.
- Use combinations such as **Win+E** normally. **Ctrl+Esc** still opens Start.
- The mapping pauses in detected games and full-screen apps. Select **Turn off** in the shortcut dialog to restore the usual Windows key behavior.

![Shortcut dialog with Windows key selected](docs/windows-key.png)

## App actions

**Right-click an app** in any category, search result or the favorites bar to see its actions. The menu shows the app name and category. You can also press **Shift+F10** or the **Menu** key on a focused app or selected search result.

- **Open** the app, copy its path or launch address, or show a file in Explorer. Executables and Windows shortcuts also offer **Run as administrator**.
- **Add to favorites** or **Remove from favorites** changes the bar. Opening the menu alone leaves favorites unchanged.
- **Move to category** lists your categories and marks the current one. **Arrange** moves an app earlier or later, sorts its category A–Z, or changes its position in favorites.
- **Rename or edit app** opens Options with the app selected. **Hide from grid** keeps the shortcut on disk. Use Undo or restore it later from **Options → Apps → Hidden apps**.

### Favorites bar

The bar keeps its own order, independent of categories.

- **Pin an app.** Drag it from a category or search result onto the star bar. The gold line shows where it will go.
- **Rearrange favorites.** Drag one icon onto another position. Hold near either end to scroll a long bar.
- **Unpin an app.** Drag it out of the bar and release. It stays in its original category, even if you drop it on a different category.
- **Sort favorites.** Click **A–Z** on the bar to keep favorites alphabetized by display name, including new pins. Click it again to restore your custom order. Dragging a favorite to a new position switches back to manual ordering.

Press **Esc** during a drag to cancel. The undo arrow and **Ctrl+Z** reverse the most recent change while the grid stays open.

## Organize your apps

Organize the launcher directly with the left mouse button.

- **Move an app.** Hover over a category, then drag an app from the panel above the grid onto a different category. You can also drag from search results. The category grid appears as soon as you start dragging a result.
- **Rearrange categories.** Drag a category onto the position you want. The other tiles shift to make room. A highlight and insertion line show the destination.
- **Reorder apps.** Drag a shortcut onto another shortcut in the same open panel. Hold near the top or bottom edge to scroll longer lists.
- **Save automatically.** Each successful drop saves immediately.

Moves update the App Grid layout only. Original files and Windows shortcuts stay where they are.

## More features

- **Type to search.** Find apps by their display name, original name, initials or category. Try `vsc` for Visual Studio Code. Use the arrow keys to select a result and Enter to open it. Esc clears the search first.
- **Quick favorites.** Click the star in a search result or press Ctrl+D on the selected result. These changes save immediately.
- **Discover installed Steam games.** App Grid reads local Steam libraries, including secondary drives, and matches existing links by game ID. Games launch through Steam. No Steam account connection is required.
- **Repair missing links.** Filter the Apps list by Missing apps and select Locate app. The replacement keeps your custom title, category and favorite setting.

## Get started

1. Run **AppGrid-Setup-x64.exe** on Windows 10 version 2004 or later, or Windows 11, with .NET Framework 4.8 or later. This is a per-user install. The installer is unsigned.
2. Open **App Grid** in Start. Right-click it and choose **Pin to taskbar** if you want quick access.
3. Give the first scan a moment. Select **Options** to tune the launcher or organize your apps.

![App Grid options showing menu behavior, keyboard shortcut, discovery and memory settings](docs/options.png)

## Make it yours

| To do this | Where to go |
| --- | --- |
| Change hover speed, close delay, size or app counts | **Options → General** |
| Start quietly at sign-in | **General → Start with Windows → Save changes** |
| Launch with a Windows key tap | **General → Set shortcut → Use Windows key → Save** |
| Set Ctrl+Space or another combination | **General → Set shortcut**. Press the keys and select **Save**. |
| Create a category | **Options → Categories → New category**. Set its name, color and optional keywords. |
| Add one or several apps | Click **+** above an open category, then **Add app**. You can also drop files onto the app list. |
| Change an app's name or category | Right-click the app and choose **Rename or edit app** or **Move to category**. |
| Reorder an app or category | Drag it to a new position, or use the up and down arrows in Options. |
| Alphabetize one category | Right-click an app inside it and choose **Arrange → Sort category A–Z**. |
| Edit a category's apps directly | Right-click the category in the launcher. |
| Keep a favorite | Use the star in **Apps** and choose **Save changes**. |
| Manage favorites in Options | In **Apps**, select the **Favorites** filter. Use the arrows for manual order or the **A–Z** toggle, then save. |
| Put an app back | Choose **Hidden apps** or **Available apps** from the filter and add it to the grid. |
| Check for installations now | **Options → General → Scan now**, then **Save changes**. |

Select **Save changes** or press **Ctrl+S** to keep your layout and startup preference. Cancel discards pending edits. The shortcut dialog saves its changes independently and applies them immediately.

**Ctrl+F** focuses search and **Ctrl+,** opens Options. **Backspace** or mouse Back collapses a category panel. **Esc** dismisses the launcher when the query is empty. **Ctrl+1** through **Ctrl+8** open the first eight categories. Page Up and Page Down cycle through all of them. Use the arrow keys to navigate.

## Discovery and privacy

App Grid reads Start menu shortcuts, desktop shortcuts, local Steam manifests, game links and packaged Windows apps. It checks in the background when opened, with a short cooldown between scans. Packaged apps are checked at most once per minute during automatic discovery. **Scan now** checks every source immediately. Standalone desktop programs appear under **Available apps** for review. Unlisted portable programs can be added by choosing an EXE, LNK or URL file. Automatic sorting uses category keywords in grid order, then built-in rules and a Programs fallback. Manual placements survive rescans.

The eight starting categories can be renamed, recolored and reordered. Removing a custom category returns its apps to Programs. Hiding an app only changes the launcher. App Grid does not uninstall programs or rearrange the Windows Start menu.

The optional shortcut helper registers Ctrl and Alt combinations with Windows. While the shortcut dialog is active or the Windows key mapping is enabled, it uses a local keyboard hook to tell a Windows key tap from a combination. It tracks which Windows key is held and whether another key was used. It never logs or transmits keystrokes.

The helper releases the shortcut in detected games, full-screen apps and some Windows busy states. Game detection uses local Games entries, common processes and window classes. Some windowed games may be missed. When Windows blocks remapping in a higher-privilege app, the original key passes through.

**Keep App Grid ready** retains the launcher and icon cache in memory between opens. Turn it off to exit after the menu closes. With this setting off, only the shortcut helper needs to stay running after sign-in. **Quit App Grid** exits both processes and keeps your preferences for next time.

The shortcut preference is stored in `HKCU\Software\ceLLro\App Grid`. Enabling startup adds a per-user **App Grid** entry under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` pointing to the launcher with `--startup`. Switching it off or uninstalling that copy removes its entry.

The layout is stored locally in `%LOCALAPPDATA%\App Grid\Popup\Layout.xml` with a backup. Existing Start Menu Groups layouts use their previous Popup directory and keep the original shortcuts. Previously ungrouped apps are listed under **Available apps** on that first import. Uninstalling leaves the layout in place. Avoid sharing these files in public bug reports because they contain personal paths.

## Build from source

Use a Windows x64 machine with .NET Framework 4.8, Windows PowerShell 5.1 or PowerShell 7, and Git. The build uses the framework C# compiler and WPF assemblies. There are no NuGet dependencies.

```powershell
git clone https://github.com/ceLLro/AppGrid.git
Set-Location AppGrid
.\Build.ps1 -Test
& '.\App Grid.exe'
```

Keep `App Grid.exe` and `Grid Shortcut.exe` together. Exit the running build through **Options → Quit App Grid** before rebuilding. To open the editor directly, run `& '.\App Grid.exe' --options`.

### Build the installer

Install [Inno Setup 7](https://jrsoftware.org/inno-setup/downloads) and run the following command.

```powershell
.\Build.ps1 -Test -Setup
```

For a custom compiler location, pass `-Compiler 'C:\Tools\Inno Setup 7\ISCC.exe'`. The installer is produced in `dist\AppGrid-Setup-x64.exe`. To verify its payload in an isolated folder, run `.\tests\SetupCheck.ps1 -Compiler 'C:\Tools\Inno Setup 7\ISCC.exe'`. The test build suppresses shortcuts, registration and launching.

### Project structure

- `src/App.cs`, `LaunchSignal.cs` and `Art.cs` manage the reusable process, activation and icon cache.
- `Launcher.cs`, `QuickAccess.cs` and `Categories.cs` render the grid, search results, favorites and flyouts.
- `AppMenu.cs` and `AppMenu.xaml` define the right-click menu and its actions.
- `GridDrag.cs` and `GridMove.cs` handle dragging, placement and undo.
- `Favorites.cs` and `FavoritesBar.cs` manage pin order, alphabetical sorting and the favorites bar.
- `Options.cs` and `Organizer.cs` implement the editor.
- `Catalog.cs`, `Discovery.cs` and `Steam.cs` handle persistence, migration, local library scanning and classification.
- `GridShortcut.cs` and `WindowsKey.cs` implement the shortcut helper and Windows key tap detection.
- `ShortcutBinding.cs` and `SignIn.cs` save the binding and manage optional startup at sign-in.
- `tests/` contains local checks. `installer/AppGrid.iss` defines the per-user installer.

Contributions are welcome. Run the tests and use sample data for screenshots or reports. The source and project icon are available under the [MIT license](LICENSE).
