# suwwhisper

Dictation for Fedora (GNOME, Wayland) that types cleaned-up text, in the spirit of Wispr Flow, for
cents a month instead of a subscription.

- **F8**: start speaking (Polish, English or both), **F8** again: the text appears at the cursor in
  any app, without "yyy", with your self-corrections applied, lists for enumerations and a style
  that fits the app (messenger, team chat, everything else).
- **F9**: select the corrected text and press F9 to save it as the right version of the last dictation.
- `suwwhisper costs`: what each model cost today and this month. Limits: 0.50 $ a day, 5 $ a month.

## Install

1. Put your OpenRouter key into `~/.config/suwwhisper/secrets.env` as `OPENROUTER_API_KEY=...` (`chmod 600`).
2. `./setup.sh` (or `just setup`). Log out and back in once so GNOME loads the extension.

`./uninstall.sh` removes it; `--purge` also deletes the settings, the dataset and the cost log.

## Configuration

`~/.config/suwwhisper/config.toml` (models, limits, which apps get which mode) and
`~/.config/suwwhisper/cleanup.md` (the cleanup instructions). Changes apply to the next dictation.

## Data

Every dictation (Opus audio, raw transcript, cleaned text, your correction) stays in
`~/.local/share/suwwhisper`; `suwwhisper dataset export` turns it into a fine-tuning file,
`suwwhisper dataset eval --stt <model>` compares speech models on your own recordings and
`suwwhisper dataset prune --older-than 90d` deletes old entries. Set `[dataset] enabled = false` to keep nothing.

## Licence

MIT, see [LICENSE](LICENSE). setup.sh downloads [whisrs](https://github.com/y0sif/whisrs) (MIT) from its
releases; the proxy uses Concentus (the BSD-style Opus licence) and Concentus.Oggfile (MIT) for Opus, Tomlyn (BSD-2-Clause) for TOML.

Development: [docs/development.md](docs/development.md).
