[**English**] · [日本語](README.ja.md)

# Headroom Taskbar — Claude Code & Codex usage in the taskbar

Headroom Taskbar shows your remaining Claude Code and Codex quota inside the Windows 11 taskbar. It has no separate window: everything is read and configured from the taskbar. It is derived from [Headroom](https://github.com/tesuheee/headroom-ai-usage-monitor), the desktop widget.

## Reading the display

Claude and Codex appear side by side, left of the notification area. The Claude logo with blue bars is Claude Code, the OpenAI logo with green bars is Codex. Text colors follow the light or dark taskbar.

| Display | Meaning |
|---|---|
| `5h` / `7d` | 5-hour window / weekly window |
| Number and bar | Quota left (%) |
| Text on the right | Time left until the reset, or its clock time |
| Yellow / red bar | At or below a threshold (50% / 30% by default) |
| Red number | At or below the red threshold, down to 0% when the window is exhausted |
| Gray | Last known value while rate limited or offline, or a 5-hour window blocked by an exhausted week |

Click (left or right) for details and settings.

### Placement

The app reads the positions of the taskbar buttons and uses only free space. As space runs out it shortens the bars, then drops the reset text. While there is still not enough room, it shows notification icons instead.

The taskbar display works on the main display of Windows 11. It does not use a public Windows extension point, so a Windows update can change its behavior.

### Notification icons

Switch with `Display > Show as notification icons`. Windows 10 always uses this form. The number is the 5-hour quota and the bottom bar the weekly quota; `!` means login required and `–` no data.

## Menu

- **Refresh now** / **Boost** (frequent refresh for a limited time)
- **Display**: location, visible services, display language, remaining / used, reset as time left / clock time
- **Refresh interval**, **Warning thresholds**
- **Claude / Codex account**: log in, log out, login method (Browser OAuth / CLI / Auto)
- **Start with Windows**
- **Menu language**: independent of the display language

## Requirements

64-bit Windows 10 / 11 with .NET Framework 4.8 or later.

## Files

- Credentials: `%USERPROFILE%\.claude\.credentials.json` and `%USERPROFILE%\.codex\auth.json`, shared with each CLI
- Settings: `%LOCALAPPDATA%\HeadroomTaskbar\settings.json`, seeded on first launch from the settings of version 1.0.0 (`HeadroomTray`) or Headroom, if present
- Logs: `%USERPROFILE%\.headroom-taskbar`

It can run alongside Headroom; each app then queries the usage APIs on its own.

## Build and test

Requires the .NET Framework 4.8 Developer Pack.

```powershell
.\build.ps1
.\tests\run-tests.ps1
```

This creates `bin\HeadroomTaskbar.exe`. The version comes from the `VERSION` file. `.\build.ps1 -Version 1.0.0` also packages a zip in `releases\`; pushing the tag `v` + `VERSION` publishes a GitHub release.

To check the display without calling the APIs, start with a [fixture](docs/fixtures/README.md):

```powershell
.\bin\HeadroomTaskbar.exe --fixture .\docs\fixtures\03-weekly-exhausted
```
