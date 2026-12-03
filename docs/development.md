# Development

## Requirements

- .NET SDK 10 (`global.json`), `just`, Node 24 and pnpm 11 (the gate, `@maniumek/suwgate`).
- `ffmpeg` (the proxy encodes Opus with it, the tests too), `shellcheck`, `gitleaks`, `python3`.
- Once: `just sync` (tools, packages, the git hooks).

## Everyday commands

```sh
just check-quick     # the quick gate (the Claude Code Stop hook runs it)
just check           # the whole gate, which CI runs on every pull request (an agent never runs it)
just test            # the .NET tests alone
just fmt             # csharpier
just record pl1      # record a sample into samples/ (gitignored)
just bench samples/*.ogg --mode messenger   # models' latency and output on the samples, real API
```

## Running it from the checkout

`dotnet run --project Suwwhisper` serves on http://127.0.0.1:8787 with the files under
`~/.config/suwwhisper`, `~/.local/share/suwwhisper` and `~/.local/state/suwwhisper`
(`XDG_*_HOME` and `SUWWHISPER_URL` move them). Stop the installed service first:
`systemctl --user stop suwwhisper`.

## Acceptance criteria

The specs live in `docs/visual/spec/`. A test that guards a criterion carries
`[Trait("criterion", "AC-<feature>-<n>")]` and its id in its name. The cleanup criteria
(AC-dyktowanie-3 to 7) are guarded on the gate only by the prompt's rules and examples; the model's
actual behaviour is checked against the real API with `just bench`.
