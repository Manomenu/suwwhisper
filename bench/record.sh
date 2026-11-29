#!/usr/bin/env bash
set -euo pipefail

usage() {
    cat <<'TXT'
Usage: bench/record.sh <name>

Records one dictation sample from the default microphone into samples/<name>.wav
(16 kHz mono) and samples/<name>.ogg (Opus, what suwwhisper sends). Ctrl+C stops it.

== Requirements ==
pw-record (PipeWire), ffmpeg
TXT
}

case "${1:-}" in
    -h | --help | "") usage; exit 0 ;;
esac

cd "$(dirname "$0")/.."
name="$1"
mkdir -p samples
out="samples/$name.wav"
echo "Recording to $out: speak, then press Ctrl+C."
trap ':' INT
pw-record --rate 16000 --channels 1 --format s16 "$out" || true
ffmpeg -loglevel error -y -i "$out" -c:a libopus -b:a 16k "samples/$name.ogg"
echo "saved $out and samples/$name.ogg"
