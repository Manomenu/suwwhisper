set shell := ["bash", "-euo", "pipefail", "-c"]

suwgate := "node_modules/.bin/suwgate"

[private]
default:
    @just --list --unsorted

# The whole gate: build with analyzers, csharpier, tests, guards, shellcheck, gitleaks (the same as CI)
check:
    @{{ suwgate }} check

# The quick gate the Claude Code Stop hook runs
check-quick:
    @{{ suwgate }} check --quick

# The .NET tests
test:
    dotnet test --project Suwwhisper.Tests

# Format the C# code
fmt:
    dotnet tool restore >/dev/null && dotnet csharpier format .

# Latency and quality of speech and cleanup models on recordings, against the real OpenRouter API
[positional-arguments]
bench *args:
    python3 -I bench/bench.py "$@"

# The cleanup prompt against the real model: fillers, self-corrections, lists, no answers, language
[positional-arguments]
eval *args:
    python3 -I bench/eval_cleanup.py "$@"

# Record one sample for the benchmark
record name:
    bench/record.sh {{ name }}

# Install suwwhisper for this user: services, GNOME extension, F8 and F9 (--dry-run shows the steps)
[positional-arguments]
setup *args:
    ./setup.sh "$@"

# Remove what setup installed (--purge also deletes the settings, the dataset and the cost log)
[positional-arguments]
uninstall *args:
    ./uninstall.sh "$@"

# Install the tools and packages from the lockfiles, and enable the git hooks
sync:
    git config core.hooksPath .githooks
    dotnet tool restore
    dotnet restore Suwwhisper.slnx
    pnpm install --frozen-lockfile
