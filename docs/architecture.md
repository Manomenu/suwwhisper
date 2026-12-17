# Architecture

## The map

- `Suwwhisper.slnx` — the .NET solution: the proxy, its tests and the guards.
- `Suwwhisper/` — the proxy and the CLI (`suwwhisper`): ASP.NET minimal API on 127.0.0.1:8787, one namespace per layer (layers.json).
- `Suwwhisper.Tests/` — xUnit v3 tests against a fake OpenRouter and a fake clock, named after the acceptance criteria.
- `Suwwhisper.Gate/` — the .NET guards of NuGet `Suwgate.Architecture`.
- `gnome-extension/` — the GNOME Shell extension that gives the proxy the focused app and the primary selection over D-Bus.
- `deploy/` — the default config, the systemd user units and the whisrs config that `setup.sh` installs.
- `prompts/` — the cleanup prompt, shared with the Android app.
- `bench/` — model benchmarks on recordings (Python, standard library) and the recorder.
- `docs/` — this map, development notes and the visual specs.
- `.claude/` — the Claude Code hooks of the gate (the quick gate after a turn that left uncommitted changes, the warning when gate files and product code meet on one branch, the ship record before a push or pull request).
- `.config/` — the pinned .NET tools (CSharpier).
- `.github/` — the CI workflow that calls suwgate's reusable gate workflow: the full gate on every pull request and push to master.
- `.githooks/` — the pre-commit hook (gitleaks and the quick gate) and the pre-push hook (the ship record).
- `.vscode/` — the editor's formatter and the schema of suwgate.yml.

## Flow of one dictation

1. F8 (GNOME shortcut) runs `whisrs toggle`; whisrs starts recording and calls `POST /control/record-start`.
2. The proxy asks the GNOME extension for the focused app and picks the mode (messenger, casual, team, terminal, other).
3. F8 again: whisrs sends the WAV to `POST /v1/audio/transcriptions`; the proxy checks the limits,
   encodes Opus, transcribes through OpenRouter, logs the cost and saves the dataset entry.
4. whisrs sends the transcript to `POST /v1/chat/completions`; the proxy replaces whisrs' prompt with
   `prompts/cleanup.md` in the mode, cleans with a 3 s timeout (the raw text on failure) and logs.
5. whisrs types the text. F9 later calls `POST /control/correct`, which stores the selection.

## Layers (layers.json)

Cli → Api → Dictation → Dataset → Spending → Desktop → OpenRouter → Settings; each uses only those to its right.
