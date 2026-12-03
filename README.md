# suwwhisper

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/visual/board/img/readme/hero-dark.png">
  <img alt="suwwhisper, dictation for GNOME. Press F8, speak Polish, English or both, press F8 again: clean text appears at the cursor in any app. whisrs + OpenRouter, LLM clean-up, Fedora and Wayland. Example: you said 'yyy hej, będę o, znaczy, koło siódmej, weź piwo', typed in Messenger 'Hej, będę koło siódmej, weź piwo'. About 1.5 s from the second F8 to text, 5 styles picked by the app, 0.50 $ daily limit (cents in practice), 0 subscriptions." src="docs/visual/board/img/readme/hero-light.png" width="100%">
</picture>

A free, Wispr Flow-style dictation for Fedora (GNOME, Wayland): you pay OpenRouter per use, cents a month.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/visual/board/img/readme/why-dark.png">
  <img alt="Plain speech-to-text versus suwwhisper. Plain: 'yyy', 'eee', 'znaczy' end up in the message; 'Wednesday, no, Thursday' stays as said; three items come out as one long sentence; the same tone for a friend, the team and the terminal; no idea what it costs. suwwhisper: fillers and false starts removed; only the final version, 'Thursday'; a list, or one line in a terminal; style chosen from the focused app; every call logged, daily and monthly limits." src="docs/visual/board/img/readme/why-light.png" width="100%">
</picture>

## How it works

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/visual/board/img/readme/flow-dark.png">
  <img alt="How a dictation flows. You: F8, speak, F8 (or 10 s of silence); the pill shows your voice level. whisrs: records the microphone to WAV and types the result. Proxy: trims silence, encodes Opus and transcribes with Voxtral via OpenRouter. Proxy: cleans up with gpt-oss-120b, capped at 3 s, in the style of the focused app. Done: text at the cursor in any app; F9 saves your correction. Every dictation: cost logged, limits checked before sending, audio and texts kept locally for model comparisons." src="docs/visual/board/img/readme/flow-light.png" width="100%">
</picture>

[whisrs](https://github.com/y0sif/whisrs) records and types; the `suwwhisper` proxy on `127.0.0.1:8787` stands
between whisrs and OpenRouter; a small GNOME Shell extension tells the proxy which app is focused and draws the pill.

### Styles by app

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/visual/board/img/readme/modes-dark.png">
  <img alt="Which style each app gets. Messenger, WhatsApp, Signal, Telegram: messenger (casual, short, no final period). Discord: casual (lowercase sentence starts). Slack, Teams, Mattermost, mail: team (clear and concise). herdr, Ptyxis, kitty, Ghostty and other terminals, also with an AI agent in them: terminal (one line, never a line break that would send the text). Everything else, such as notes, docs and prompts: other (precise, lists and paragraphs)." src="docs/visual/board/img/readme/modes-light.png" width="100%">
</picture>

`suwwhisper apps` lists the apps you dictate in and the style each gets, so you can add one to `modes.rules`.

## What you get

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/visual/board/img/readme/features-dark.png">
  <img alt="Features. The pill at the bottom of the screen: voice bars while recording, a wave while cleaning, short confirmations (GNOME extension). F9 correction: select the right text and press F9 to store what it should have been, for later comparisons or fine-tuning (local dataset). Limits of 0.50 $ a day and 5 $ a month: F8 over a limit stops at once, the daily one resets with one click (costs.jsonl). Polish and English mixed in one sentence: the language is detected per dictation, another script is retried as Polish. Pay for speech only: 10 s of silence ends a recording and quiet edges never leave the laptop. CLI: status, costs, history, apps, logs, dataset export, eval and prune." src="docs/visual/board/img/readme/features-light.png" width="100%">
</picture>

<img alt="The pill in four states, Catppuccin Mocha: red microphone with voice bars while recording; mauve sparkles with a moving wave while cleaning up; green check 'Correction saved (14:32)'; yellow warning 'Old selection (14:03)'." src="docs/visual/board/img/readme/pill-states.png" width="320"> <img alt="Over the daily limit the pill asks 'Daily limit · reset?' and a Yes / No chip appears to its right." src="docs/visual/board/img/readme/pill-limit.png" width="480">

`suwwhisper demo limit|monthly|saved|warn` shows the pill in a given state.

## Install

Requirements: Fedora with GNOME on Wayland, .NET SDK 10, `ffmpeg`, `curl`, an [OpenRouter](https://openrouter.ai) key.

```sh
mkdir -p ~/.config/suwwhisper
printf 'OPENROUTER_API_KEY=%s\n' 'sk-or-...' > ~/.config/suwwhisper/secrets.env
chmod 600 ~/.config/suwwhisper/secrets.env
./setup.sh            # or: just setup;  --dry-run shows the steps
```

Then log out and back in once, so GNOME loads the extension. `setup.sh` builds the proxy into
`~/.local/lib/suwwhisper`, installs whisrs from its releases into `~/.local/bin`, writes
`~/.config/whisrs/config.toml` (keeping a backup), adds the shortcuts **F8** (dictate) and **F9** (save a
correction) and enables the user services `suwwhisper` and `whisrs`. `./uninstall.sh` removes it all;
`--purge` also deletes the settings, the dataset and the cost log.

## Use

| Key or command | What it does |
| :- | :- |
| **F8**, speak, **F8** | dictate; 10 s of silence also ends the recording |
| select text, **F9** | save it as the correction of the last dictation (within 15 min) |
| `suwwhisper` | status and the list of commands |
| `suwwhisper status` | is the proxy, whisrs and the extension running, today's spend |
| `suwwhisper costs` | spend today and this month, per model |
| `suwwhisper history [N]` | the last dictations: said, typed, style, app, time |
| `suwwhisper apps` | apps you dictate in and the style each gets |
| `suwwhisper reset-daily` | count the daily limit from now (the pill's **Yes**) |
| `suwwhisper logs [N]` | logs of both services |
| `suwwhisper dataset export [--out FILE]` | the dataset as a chat-format JSONL for fine-tuning |
| `suwwhisper dataset eval --stt MODEL... [--last N]` | compare speech models on your own recordings |
| `suwwhisper dataset prune --older-than 90d \| --all` | delete old entries with their audio |

## Configuration

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/visual/board/img/readme/settings-dark.png">
  <img alt="Main settings. Speech model, models.normal.stt: Voxtral Small or any OpenRouter speech model. Clean-up model, models.normal.cleanup: gpt-oss-120b:nitro or any chat model. Limits, limits.daily_usd and limits.monthly_usd: 0.50 $ and 5 $. Silence stop, dictation.silence_stop_seconds: 10 s, 0 turns it off. Modes, modes.rules: an app id or a window title maps to a style, the first match wins. Keep the dataset, dataset.enabled: on." src="docs/visual/board/img/readme/settings-light.png" width="100%">
</picture>

`~/.config/suwwhisper/config.toml` holds models, limits, languages, the silence stop and the app → style rules;
`~/.config/suwwhisper/cleanup.md` holds the clean-up instructions. Both apply to the next dictation, without a restart.

<details><summary>All keys</summary>

| Key | Default | Meaning |
| :- | :- | :- |
| `models.normal.stt` | Voxtral Small Transcribe 3 | speech-to-text model, an OpenRouter model id |
| `models.normal.cleanup` | gpt-oss-120b, fastest provider | clean-up model, an OpenRouter model id |
| `limits.daily_usd` / `monthly_usd` | `0.50` / `5.00` | spend limits; over one, F8 stops at once |
| `limits.warn_at` | `0.8` | one notification at 80 % of a limit |
| `dictation.language` | `""` | empty: detect per dictation; a code forces one language |
| `dictation.languages` | `["pl", "en"]` | a transcript in another script is retried with the first one |
| `dictation.cleanup_timeout_ms` | `3000` | slower clean-up types the raw transcript |
| `dictation.correction_window_minutes` | `15` | how long F9 can correct the last dictation |
| `dictation.silence_stop_seconds` | `10` | silence that ends a recording, `0` = off |
| `dictation.silence_level` / `silence_share_of_peak` | `0.2` / `0.35` | what counts as silence (whisrs level 0–1) |
| `dataset.enabled` | `true` | keep audio and texts in `~/.local/share/suwwhisper` |
| `dataset.opus_bitrate_kbps` | `16` | Opus bitrate of the stored and sent audio |
| `[[modes.rules]]` | see `deploy/config.toml` | `mode`, `app` (id or window class parts), `title` (window title parts) |

</details>

## Data

Every dictation (Opus audio, raw transcript, cleaned text, your correction, the app) stays in
`~/.local/share/suwwhisper`; every paid call is a line in `~/.local/state/suwwhisper/costs.jsonl`. Only the
dictation itself goes to OpenRouter (and your recordings, when you run `dataset eval`).

## Development

See [docs/development.md](docs/development.md) and [AGENTS.md](AGENTS.md); the gate is `just check`,
which CI runs on every pull request after `suwgate ship` recorded the tree.
The pictures in this README are panels of `docs/visual/board/readme.html`: edit it, then render it with the
suwagent plugin's `vdoc.py render docs/visual/board/readme.html`.

## Licence

MIT, see [LICENSE](LICENSE). setup.sh downloads [whisrs](https://github.com/y0sif/whisrs) (MIT) from its
releases; the proxy uses Concentus (the BSD-style Opus licence) and Concentus.Oggfile (MIT) for Opus, Tomlyn (BSD-2-Clause) for TOML.
