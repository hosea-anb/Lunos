# Lunos • 1.0.0 preview

## Included

- .NET 10 WPF desktop executable, a Visual Studio solution, build script, self-contained x64 publish, Inno Setup per-user installer and portable executable.
- Eight-step guide, 19 settings pages, local SQLite profiles, JSON import/export, previous profile, twelve palettes, palette editor, image accent sampling, three procedural landscapes, static wallpaper rotation.
- Floating top bar, configurable module order, clock/calendar, system counters, active title, settings shortcuts, app dock with file icons, running window controls, pin reordering, edge reveal, configurable displays.
- Launcher with Start menu shortcut scanning, fuzzy matching, last selection priority, calculations, conversions, settings, theme preview, workspace commands and explicit file/web search.
- Four layouts, automatic and manual arrangement, gaps, process exclusions, floating exceptions, directional focus, swap and resize, five session groups.
- Widgets for clocks, notes, checklist, focus timer, memory, CPU history, storage, power, throughput, media transport and optional output level visualization. Tray, emergency shortcut, startup opt-in, safe launch and interrupted session detection.

## Verification scope

The packaged executable has a test entry point. The test report accompanies the source. Tests use a separate profile and construct hidden Windows surfaces. They do not register shortcuts, apply desktop settings, capture audio, move other windows, write startup entries, or run the installer. No performance targets have been verified.

## Remaining work

- Tray activation, DWM previews, new hotkeys and focus changes need hands-on testing.
- Live Windows 10/11, DPI, multiple displays, games, accessibility, audio devices, sign-in, conflicts, crash recovery and install/uninstall testing. Binaries are unsigned. This is a development preview.
- The current single application project uses separate C# modules and a bound observable profile store. More view-model separation, dependency injection, structured logging and automated integration coverage remain.
- Translucent WPF panels use solid fallback surfaces. The switcher uses DWM thumbnails when available. No system-wide rounding, DWM blur, dock hover previews, animated wallpaper hosting, per-monitor background selection, weather feed, GPU graphs, native notification history or clipboard capture. No automatic Windows taskbar hiding.
- Media control currently exposes track, artist and transport. No album art, progress seeking or spectrum modes. Several device controls open Windows Settings.
- Shell surfaces are overlays. They do not reserve Windows work area, so they may cover maximized app controls. Hide or disable the affected module. Mixed-DPI positioning and fullscreen detection need real-device testing. Widgets are ordinary bottom-ordered windows. Show Desktop can affect them.
- Workspace groups use minimize/restore, not native virtual desktops. Window and group records do not survive process termination. App-enforced minimum sizes may cause overlap. No persistent workspace app rules or cross-session window recovery.
- Preview is illustrative. System activity on the dashboard refreshes when revisited. The shell samples data periodically. The launcher scans shortcut folders on open and does not enumerate every packaged app. Pins and immediate widget actions are separate from draft changes.
- Do not use wallpaper management with Spotlight or multiple distinct monitor backgrounds. Restore is limited to one previous static path. No bundled third-party fonts. Review dependencies and licensing before redistribution.
