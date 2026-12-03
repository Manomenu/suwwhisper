# suwwhisper

Free dictation for Fedora (GNOME, Wayland), in the spirit of Wispr Flow: press F8, speak Polish or
English, press F8 again, and cleaned-up text is typed at the cursor. F9 saves the selected text as a
correction of the last dictation.

whisrs (hotkey target, microphone, typing) talks to the suwwhisper proxy on 127.0.0.1:8787, which
sends the audio as Opus to OpenRouter for speech-to-text, cleans the transcript with an LLM in a mode
picked from the focused app, logs every cost, enforces the daily and monthly limits and keeps the
dataset. See docs/architecture.md for the map and the flow.

Read @AGENTS.shared.md first: the rules every repository of the stack shares. This file adds this repository's own and wins where it says otherwise.

## Commands

- `just check-quick`: the quick gate the Stop hook runs
- `just check`: the whole gate, which runs in CI (`.github/workflows/ci.yml`); an agent never runs it, it
  ships with `suwgate ship` (`/suwgate:ship`) and lets CI run the full gate
- `just test`: the .NET tests
- `just bench samples/*.ogg`: latency and quality of models on recordings, against the real API
- `./setup.sh` / `./uninstall.sh`: install for the current user (services, extension, F8 and F9)
- `suwwhisper costs`, `suwwhisper dataset export|eval|prune`: the installed CLI

## Specs

Living specs with acceptance criteria are in docs/visual/spec/. Every test that guards a criterion
carries its id in its name (`AC_dyktowanie_9_...`).

## Always careful

- The OpenRouter key: only in `.env` (gitignored) and `~/.config/suwwhisper/secrets.env`, never in a
  commit, a log line or a notification.
- The dataset and the cost log hold private messages: they live under `~/.local/share/suwwhisper`
  and `~/.local/state/suwwhisper`, never in the repository.
- `prompts/cleanup.md` is shared with the future Android app: keep it plain text with `{mode}`.
