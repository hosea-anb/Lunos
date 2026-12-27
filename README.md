# Lunos

**A floating desktop companion for Windows.** Open a workspace, find an app and glance at your day from a small bar above your windows.

[Download the preview](https://github.com/hosea-anb/Lunos/releases) · [Implementation status](PROGRESS.md) · [Build from source](#developer-notes)

![Lunos settings](docs/Dashboard.png)

Lunos grew out of the original LunaShell C# project. The interface, window manager, themes and landscape artwork live here. Screenshots are rendered by Lunos using a test profile.

## Desktop controls

| Action | Control |
| --- | --- |
| Home with notes, tasks, media and system activity | Click the moon or press Ctrl + Alt + D |
| Filter windows by title or app and preview the selection | Ctrl + Alt + W, then ↑ or ↓ and Enter |
| Audio, devices and power | Ctrl + Alt + A |
| Search applications | Alt + Space |
| Background apps | Click the tray chevron. When the overflow control is unavailable, Lunos opens taskbar settings. |
| Exit | Ctrl + Alt + F12 |

Lunos keeps the Windows taskbar and Alt + Tab available. Try `Lunos.exe --try` for a layout preview without automatic tiling, global hotkeys, audio capture or wallpaper changes.

<details><summary>Theme gallery</summary>

![Lunos themes](docs/Themes.png)

</details>

## Windows x64 preview

A Windows x64 shell companion. Keep Explorer running. Use Windows 11 or Windows 10 build 19041 and later. No separate .NET installation is needed for the published executable.

## First run

1. Run Lunos.exe directly or use Lunos-Setup.exe for a per-user installation. Both are unsigned preview builds. Use one copy at a time.
2. Walk through the eight setup pages or pick a page from the sidebar. The illustrated preview shows the chosen landscape even when wallpaper changes are off.
3. Try a theme and a dock first. To get the illustrated background, choose Wallpapers and turn on Apply wallpaper. For an existing slideshow, Spotlight, or different wallpapers per screen, keep wallpaper changes off. Only one static image path is backed up.
4. Click Apply desktop and confirm. Closing settings while active leaves a tray icon. Double-click it to reopen settings. Normal launches open the editor. Optional sign-in launch applies your saved settings.
5. Use Restore Windows desktop to stop modules, undo tracked moves and disable startup. Exit Lunos also stops modules but preserves your sign-in preference. Ctrl + Alt + F12 exits when available.

## Desktop

- Click the search icon or press Alt + Space. If Windows reserves this shortcut, choose another in Shortcuts. Type an app name, a page, a theme, a calculation, or a conversion such as 2 kg to lb. Arrow keys select results. Enter runs a result and Esc closes. Web searches send the selected query to Google. File searches open Windows Search. Search indexes Start menu and desktop links each time it opens.
- Right-click a running window on the dock to pin it, assign a workspace or request close. Drag pinned icons to reorder. Use the Dock page to add executable files or shortcuts. The dock sits inside the work area. Auto-hide reveals it near the edge of that area.
- The five groups minimize assigned windows in other groups. Unassigned windows remain visible. Assignments last for the session. Restore minimized windows using the Windows taskbar if interrupted.
- Automatic tiling can move windows on every monitor. Use exclusions such as notepad, explorer. A manual tile is a separate confirmed action. Very small cells, maximized, fullscreen and non-resizable windows are skipped. Some applications enforce their own size and placement. The original positions are held in memory until restore or exit.
- Drag widgets by their background. To edit the checklist use a vertical bar between items. Clicking a task removes it. Pins, checklist changes and widget moves save immediately. Other settings are drafts until Apply.
- Audio playback capture is optional and local. No audio files are created. The meter shows peak amplitude over time. Media buttons depend on the active Windows media session.
- Quick controls link to Windows for device settings. Use Win + N for Windows 11 notifications. Windows controls the taskbar and its auto-hide preference.

## Recovery and removal

Right-click the tray icon and exit before uninstalling or switching copies. If a session was interrupted, reopen Lunos to attempt static wallpaper recovery. Open Lunos.exe --safe to start with modules off. If needed, select your previous background in Windows Personalization. Save the previous image separately before trying wallpaper changes. If the profile database is damaged, close the app and move state.db from %LOCALAPPDATA%\Lunos to a backup folder.

Remove the installed version via Windows Installed apps. For the portable version use Restore Windows desktop first, exit, then remove the executable. Profiles, notes, generated wallpaper, recent result name and logs are local to %LOCALAPPDATA%\Lunos and retained after uninstall. Delete that folder separately if you no longer need those files. Do not share profile exports containing private paths or notes.

## Developer notes

Use the .NET 10 SDK, Windows x64 and Inno Setup 7. Open Lunos.sln or run ./Build.ps1 -Compiler 'path to ISCC.exe' in PowerShell. NuGet access is needed on a fresh machine. Build.ps1 writes the portable app and installer in the parent folder. tests/Check.ps1 runs the packaged test mode. Generated test files go under src/bin/test-output.

Settings.xaml and Settings.cs build the editor. Model.cs owns SQLite and JSON validation. Ui.cs contains shared visual helpers and the original landscape renderer. Native.cs isolates Win32 and layout math. App.cs manages lifetime, tray, dock, bar and hotkeys. Extras.cs implements widgets, launcher and controls. Hub.cs adds the home panel, tray integration and searchable DWM window previews. Tests.cs runs isolated checks. Review PROGRESS.md for limitations before deployment.
