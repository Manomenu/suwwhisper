#!/usr/bin/env bash
set -euo pipefail

usage() {
    cat <<'TXT'
Usage: ./uninstall.sh [--purge]

Removes what setup.sh installed: the user services, the shortcuts, the GNOME extension,
the proxy and whisrs binaries. Configuration, the dataset and the cost log stay
unless --purge is given (~/.config/suwwhisper, ~/.local/share/suwwhisper, ~/.local/state/suwwhisper).

== Requirements ==
systemctl, gsettings, gnome-extensions
TXT
}

PURGE=0
case "${1:-}" in
    -h | --help) usage; exit 0 ;;
    --purge) PURGE=1 ;;
    "") ;;
    *) usage >&2; exit 2 ;;
esac

CONFIG="${XDG_CONFIG_HOME:-$HOME/.config}"
KEYS="/org/gnome/settings-daemon/plugins/media-keys/custom-keybindings"

systemctl --user disable --now suwwhisper.service whisrs.service 2>/dev/null || true
rm -f "$CONFIG/systemd/user/suwwhisper.service" "$CONFIG/systemd/user/whisrs.service"
systemctl --user daemon-reload

list="$(gsettings get org.gnome.settings-daemon.plugins.media-keys custom-keybindings)"
for id in suwwhisper-dictate suwwhisper-correct; do
    list="${list//, \'$KEYS\/$id\/\'/}"
    list="${list//\'$KEYS\/$id\/\', /}"
    list="${list//\'$KEYS\/$id\/\'/}"
    gsettings reset-recursively "org.gnome.settings-daemon.plugins.media-keys.custom-keybinding:$KEYS/$id/" || true
done
gsettings set org.gnome.settings-daemon.plugins.media-keys custom-keybindings "$list"

gnome-extensions disable suwwhisper@manomenu.github.io 2>/dev/null || true
rm -rf "$HOME/.local/share/gnome-shell/extensions/suwwhisper@manomenu.github.io"
rm -rf "$HOME/.local/lib/suwwhisper"
rm -f "$HOME/.local/bin/suwwhisper" "$HOME/.local/bin/whisrs" "$HOME/.local/bin/whisrsd"

if [[ $PURGE -eq 1 ]]; then
    rm -rf "$CONFIG/suwwhisper" "$HOME/.local/share/suwwhisper" "$HOME/.local/state/suwwhisper"
fi
echo "suwwhisper removed"
