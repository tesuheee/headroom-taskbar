[**English**] · [日本語](README.ja.md)

# Headroom Taskbar

Headroom Taskbar shows your remaining AI quota inside the Windows 11 taskbar. It has no separate window: everything is read and configured from the taskbar. It is derived from [Headroom](https://github.com/tesuheee/headroom-ai-usage-monitor), the desktop widget.

Supported services:

- Codex
- Claude Code
- Muse
- Gemini

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/taskbar-dark.png">
  <img src="docs/images/taskbar-light.png" alt="Windows taskbar with the Claude, Codex, Muse and Gemini usage between the app buttons and the notification area">
</picture>

## Reading the display

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/usage-dark.png">
  <img src="docs/images/usage-light.png" width="880" alt="Claude, Codex, Muse and Gemini usage in the taskbar: percentage, bar and time until reset for each window">
</picture>

The services appear side by side, left of the notification area:

- Claude logo, blue bars: Claude Code
- OpenAI logo, green bars: Codex
- Muse logo, purple bars: [Muse](#muse)
- Gemini logo, cyan bars: [Gemini](#gemini)

Claude Code and Codex are shown at first. Choose the services in the `Display` menu and their order with `Display > Order`. Text colors follow the light or dark taskbar.

| Display | Meaning |
|---|---|
| `5h` / `7d` | 5-hour window / weekly window |
| Number and bar | Quota left (%) |
| Text on the right | Time left until the reset, or its clock time |
| Yellow / red bar | At or below a threshold (50% / 30% by default) |
| Red number | At or below the red threshold, down to 0% when the window is exhausted |
| Gray | Last known value while rate limited or offline, or a 5-hour window blocked by an exhausted week |

- Left-click a percentage or bar to switch between remaining and used for all services. Bars and numbers count down from 99% for remaining and up from 0% for used.
- Left-click a reset time to switch between a countdown and the reset date and time. This switches both the 5-hour and weekly windows across all services. Use the Display menu for individual settings.
- Left-click a logo or right-click anywhere on the strip for details and settings.

### Placement

The app reads the positions of the taskbar buttons and uses only free space. As space runs out it shortens the bars, then drops the reset text. While there is still not enough room, it shows notification icons instead.

The taskbar display works on the main display of Windows 11. It does not use a public Windows extension point, so a Windows update can change its behavior.

### Notification icons

Switch with `Display > Show as notification icons`. Windows 10 always uses this form. The number is the 5-hour quota and the bottom bar the weekly quota; `!` means login required and `–` no data.

## Muse

`Display > Show Muse` adds the weekly quota of [muse.ai](https://muse.ai), Meta's personal agent. A second row marked `+` shows the balance of additional tokens, if the account has any. Choose `Log in…` and sign in on the site itself in the window that opens; the window closes once the usage can be read. The session stays in a browser profile of this app, which reads neither the password nor the cookies. `Log out` clears the profile.

Muse has no 5-hour window and no official usage API. The app reads the value behind the site's settings dialog, so a change to muse.ai can break it. Muse refreshes at most every 5 minutes and needs the [WebView2 runtime](https://developer.microsoft.com/microsoft-edge/webview2/), which is part of Windows 11.

## Gemini

`Display > Show Gemini` adds the 5-hour and weekly limits of the Gemini app, the values on [gemini.google.com/usage](https://gemini.google.com/usage). They are separate from the quotas of Gemini CLI, Antigravity and the Gemini API. Choose `Log in…` and sign in to Google in the window that opens. As with Muse, the session stays in a browser profile of this app, which reads neither the password nor the cookies, and `Log out` clears the profile.

There is no official usage API, so a change to the site can break it. Gemini refreshes at most every 5 minutes and needs the WebView2 runtime.

## Trademarks

This is an unofficial app, not affiliated with Anthropic, OpenAI, Meta or Google. The logos are trademarks of their owners.

## Menu

- **Refresh now** / **Boost** (frequent refresh for a limited time)
- **Display**: location, visible services and their order, display language, remaining / used, reset as time left / clock time
- **Refresh interval**, **Warning thresholds**
- **Claude / Codex / Muse / Gemini account**: log in, log out; for Claude and Codex also the login method (Browser OAuth / CLI / Auto)
- **Start with Windows**
- **Menu language**: independent of the display language

## Requirements

64-bit Windows 10 / 11 with .NET Framework 4.8 or later.

## Files

- Credentials: `%USERPROFILE%\.claude\.credentials.json` and `%USERPROFILE%\.codex\auth.json`, shared with each CLI
- Settings: `%LOCALAPPDATA%\HeadroomTaskbar\settings.json`, seeded on first launch from the settings of version 1.0.0 (`HeadroomTray`) or Headroom, if present
- Muse and Gemini sign-in: `%LOCALAPPDATA%\HeadroomTaskbar\muse-browser` and `gemini-browser`
- Logs: `%USERPROFILE%\.headroom-taskbar`

It can run alongside Headroom; each app then queries the usage APIs on its own.

## Build and test

Requires the .NET Framework 4.8 Developer Pack. The first build downloads the WebView2 SDK from nuget.org into `packages\`.

```powershell
.\build.ps1
.\tests\run-tests.ps1
```

This creates `bin\HeadroomTaskbar.exe`. The version comes from the `VERSION` file. `.\build.ps1 -Version 1.0.0` also packages a zip in `releases\`; pushing the tag `v` + `VERSION` publishes a GitHub release.

To check the display without calling the APIs, start with a [fixture](docs/fixtures/README.md):

```powershell
.\bin\HeadroomTaskbar.exe --fixture .\docs\fixtures\03-weekly-exhausted
```
