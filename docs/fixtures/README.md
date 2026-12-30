# Headroom Taskbar Fixtures

These fixtures are used with `HeadroomTaskbar.exe --fixture <folder>` to verify parser and UI states without calling the live APIs.

Each scenario contains:

- `claude.json`: response shaped like Claude usage API output.
- `codex.json`: response shaped like Codex usage API output.
- `muse.json`: message shaped like the output of `src/muse-usage.js`. Muse appears once it is switched on in the menu.
- `gemini.json`: message shaped like the output of `src/gemini-usage.js`. Gemini appears once it is switched on in the menu.

Scenarios:

- `01-ok`: both services have normal usage values.
- `02-five-hour-exhausted`: the 5-hour window is exhausted.
- `03-weekly-exhausted`: the weekly window is exhausted.
- `04-login-required`: both services show login required.
- `05-no-data`: responses are intentionally missing usage values.
