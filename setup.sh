#!/usr/bin/env bash
set -euo pipefail

usage() {
    cat <<'TXT'
Usage: ./setup.sh [--dry-run]

Installs suwwhisper for the current user on Fedora (GNOME, Wayland):
  - builds the proxy into ~/.local/lib/suwwhisper (link: ~/.local/bin/suwwhisper)
  - installs whisrs from its GitHub release into ~/.local/bin
  - writes ~/.config/whisrs/config.toml (a backup is kept if one exists)
  - checks ~/.config/suwwhisper/secrets.env holds OPENROUTER_API_KEY (the key never lives in the repository)
  - installs the GNOME extension and two shortcuts: F8 dictate, F9 save a correction
  - enables the user services suwwhisper and whisrs

== Requirements ==
dotnet (SDK 10), ffmpeg, curl, gdbus, notify-send, gsettings, gnome-extensions, tar
Safe to run again.
TXT
}

DRY=0
case "${1:-}" in
    -h | --help) usage; exit 0 ;;
    --dry-run) DRY=1 ;;
    "") ;;
    *) usage >&2; exit 2 ;;
esac

REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
WHISRS_VERSION="v0.2.2"
UUID="suwwhisper@manomenu.github.io"
CONFIG="${XDG_CONFIG_HOME:-$HOME/.config}"
UNITS="$CONFIG/systemd/user"
LIB="$HOME/.local/lib/suwwhisper"
BIN="$HOME/.local/bin"
KEYS="/org/gnome/settings-daemon/plugins/media-keys/custom-keybindings"

run() {
    echo "+ $*"
    if [[ $DRY -eq 0 ]]; then "$@"; fi
}

need() {
    local missing=()
    for tool in dotnet ffmpeg curl gdbus notify-send gsettings gnome-extensions tar; do
        command -v "$tool" >/dev/null || missing+=("$tool")
    done
    if [[ ${#missing[@]} -gt 0 ]]; then
        echo "Missing: ${missing[*]}" >&2
        exit 1
    fi
}

install_proxy() {
    run dotnet publish "$REPO/Suwwhisper/Suwwhisper.csproj" -c Release -o "$LIB" --nologo -v quiet
    run mkdir -p "$BIN"
    run ln -sf "$LIB/suwwhisper" "$BIN/suwwhisper"
}

install_whisrs() {
    if [[ -x "$BIN/whisrsd" ]] && "$BIN/whisrs" --version 2>/dev/null | grep -q "${WHISRS_VERSION#v}"; then
        echo "whisrs ${WHISRS_VERSION} already installed"
        return
    fi
    local tmp
    tmp="$(mktemp -d)"
    run curl -fsSL -o "$tmp/whisrs.tar.gz" \
        "https://github.com/y0sif/whisrs/releases/download/${WHISRS_VERSION}/whisrs-linux-$(uname -m)-minimal.tar.gz"
    run tar -xzf "$tmp/whisrs.tar.gz" -C "$tmp"
    if [[ $DRY -eq 0 ]]; then
        install -m 755 "$(find "$tmp" -type f -name whisrs | head -1)" "$BIN/whisrs"
        install -m 755 "$(find "$tmp" -type f -name whisrsd | head -1)" "$BIN/whisrsd"
    fi
    rm -rf "$tmp"
}

configure_whisrs() {
    local target="$CONFIG/whisrs/config.toml"
    run mkdir -p "$CONFIG/whisrs"
    if [[ -f "$target" ]] && ! cmp -s "$target" "$REPO/deploy/whisrs-config.toml"; then
        run cp "$target" "$target.bak-$(date +%Y%m%d%H%M%S)"
    fi
    run install -m 600 "$REPO/deploy/whisrs-config.toml" "$target"
}

configure_secrets() {
    local target="$CONFIG/suwwhisper/secrets.env"
    run mkdir -p "$CONFIG/suwwhisper"
    if ! grep -q '^OPENROUTER_API_KEY=.' "$target" 2>/dev/null; then
        echo "Put OPENROUTER_API_KEY=... into $target (chmod 600), then run setup again" >&2
        exit 1
    fi
    run chmod 600 "$target"
}

check_uinput() {
    if [[ -r /dev/uinput && -w /dev/uinput ]]; then
        return
    fi
    echo "whisrs needs /dev/uinput to type; installing its udev rule (sudo)"
    run sudo install -m 644 /dev/stdin /etc/udev/rules.d/99-whisrs.rules <<'RULE'
KERNEL=="uinput", SUBSYSTEM=="misc", MODE="0660", GROUP="input", TAG+="uaccess", OPTIONS+="static_node=uinput"
RULE
    run sudo udevadm control --reload-rules
    run sudo udevadm trigger /dev/uinput
}

install_extension() {
    local dir="$HOME/.local/share/gnome-shell/extensions/$UUID"
    run mkdir -p "$dir"
    run cp -r "$REPO/gnome-extension/metadata.json" "$REPO/gnome-extension/extension.js" "$REPO/gnome-extension/stylesheet.css" "$REPO/gnome-extension/icons" "$dir/"
    if ! gnome-extensions enable "$UUID" 2>/dev/null; then
        local enabled
        enabled="$(gsettings get org.gnome.shell enabled-extensions)"
        if [[ "$enabled" != *"'$UUID'"* ]]; then
            if [[ "$enabled" == "@as []" || "$enabled" == "[]" ]]; then
                enabled="['$UUID']"
            else
                enabled="${enabled%]}, '$UUID']"
            fi
            run gsettings set org.gnome.shell enabled-extensions "$enabled"
        fi
        echo "The extension loads after you log out and back in (GNOME on Wayland)"
    fi
}

shortcut() {
    local id="$1" name="$2" key="$3" command="$4" path list
    path="$KEYS/$id/"
    list="$(gsettings get org.gnome.settings-daemon.plugins.media-keys custom-keybindings)"
    if [[ "$list" != *"$path"* ]]; then
        if [[ "$list" == "@as []" || "$list" == "[]" ]]; then
            list="['$path']"
        else
            list="${list%]}, '$path']"
        fi
        run gsettings set org.gnome.settings-daemon.plugins.media-keys custom-keybindings "$list"
    fi
    local schema="org.gnome.settings-daemon.plugins.media-keys.custom-keybinding:$path"
    run gsettings set "$schema" name "$name"
    run gsettings set "$schema" binding "$key"
    run gsettings set "$schema" command "$command"
}

install_services() {
    run mkdir -p "$UNITS"
    run install -m 644 "$REPO/deploy/suwwhisper.service" "$REPO/deploy/whisrs.service" "$UNITS/"
    run systemctl --user daemon-reload
    run systemctl --user enable suwwhisper.service whisrs.service
    run systemctl --user restart suwwhisper.service whisrs.service
}

need
install_proxy
install_whisrs
configure_whisrs
configure_secrets
check_uinput
install_extension
shortcut suwwhisper-dictate "suwwhisper: dyktowanie" F8 "$BIN/whisrs toggle"
shortcut suwwhisper-correct "suwwhisper: zapisz poprawkę" F9 "curl -s -m 2 -X POST http://127.0.0.1:8787/control/correct"
install_services
echo "Done. F8: dictate, F9: save the selected text as a correction. Costs: suwwhisper costs"
