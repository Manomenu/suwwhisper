#!/usr/bin/env python3
"""Latency and quality benchmark: speech-to-text + LLM cleanup via OpenRouter.

Usage:
  bench/bench.py samples/*.wav                    # default model sets
  bench/bench.py --stt openai/whisper-large-v3-turbo --llm openai/gpt-oss-120b:nitro samples/a.wav
  bench/bench.py --mode messenger samples/a.wav

Reads OPENROUTER_API_KEY from ~/.config/suwwhisper/secrets.env. Stdlib only.
Writes bench/results/<timestamp>.md with every transcript and cleaned text.
"""
import argparse
import base64
import http.client
import json
import pathlib
import statistics
import sys
import time

ROOT = pathlib.Path(__file__).resolve().parent.parent
HOST = "openrouter.ai"

DEFAULT_STT = [
    "microsoft/mai-transcribe-2",
    "x-ai/grok-stt-2.0",
    "mistralai/voxtral-small-transcribe-3-0",
    "elevenlabs/scribe-v2",
    "openai/whisper-large-v3-turbo",
]
DEFAULT_LLM = [
    "openai/gpt-oss-120b:nitro",
    "meta-llama/llama-3.3-70b-instruct:nitro",
    "google/gemini-2.5-flash-lite",
    "anthropic/claude-haiku-5.5",
    "mistralai/mistral-small-3.2-24b-instruct",
]


SECRETS = pathlib.Path.home() / ".config" / "suwwhisper" / "secrets.env"


def load_key():
    for line in SECRETS.read_text().splitlines():
        if line.startswith("OPENROUTER_API_KEY="):
            return line.split("=", 1)[1].strip().strip('"').strip("'")
    sys.exit(f"OPENROUTER_API_KEY missing in {SECRETS}")


class Client:
    """One kept-alive HTTPS connection, like a real dictation daemon would hold."""

    def __init__(self, key):
        self.key = key
        self.conn = http.client.HTTPSConnection(HOST, timeout=60)

    def post(self, path, body):
        data = json.dumps(body).encode()
        headers = {
            "Authorization": f"Bearer {self.key}",
            "Content-Type": "application/json",
            "X-Title": "suwwhisper-bench",
        }
        for attempt in (1, 2):
            try:
                t0 = time.perf_counter()
                self.conn.request("POST", path, data, headers)
                resp = self.conn.getresponse()
                raw = resp.read()
                dt = time.perf_counter() - t0
                break
            except (http.client.HTTPException, OSError):
                self.conn.close()
                self.conn = http.client.HTTPSConnection(HOST, timeout=60)
                if attempt == 2:
                    raise
        try:
            out = json.loads(raw)
        except json.JSONDecodeError:
            out = {"error": raw[:300].decode(errors="replace")}
        if resp.status != 200:
            out = {"error": out.get("error", out), "status": resp.status}
        return out, dt


def stt(client, model, audio_b64, fmt, language):
    body = {"model": model, "input_audio": {"data": audio_b64, "format": fmt}}
    if language:
        body["language"] = language
    out, dt = client.post("/api/v1/audio/transcriptions", body)
    if "error" in out:
        return None, dt, out
    return out.get("text", "").strip(), dt, out.get("usage", {})


def cleanup(client, model, system, text, no_reasoning):
    body = {
        "model": model,
        "messages": [
            {"role": "system", "content": system},
            {"role": "user", "content": f"<transcript>\n{text}\n</transcript>"},
        ],
        "temperature": 0.2,
        "max_tokens": 2000,
        "usage": {"include": True},
    }
    if no_reasoning:
        # gpt-oss has mandatory reasoning; "low" is the smallest it accepts
        body["reasoning"] = {"effort": "low" if "gpt-oss" in model else "none", "exclude": True}
    out, dt = client.post("/api/v1/chat/completions", body)
    if "error" in out:
        return None, dt, out
    msg = out["choices"][0]["message"].get("content") or ""
    return msg.strip(), dt, {"provider": out.get("provider"), **(out.get("usage") or {})}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("files", nargs="+", type=pathlib.Path)
    ap.add_argument("--stt", nargs="+", default=DEFAULT_STT)
    ap.add_argument("--llm", nargs="+", default=DEFAULT_LLM)
    ap.add_argument("--mode", default="other", choices=["messenger", "team", "other"])
    ap.add_argument("--language", default="pl", help="ISO-639-1, empty for auto")
    ap.add_argument("--repeat", type=int, default=1, help="LLM calls per combination")
    ap.add_argument("--keep-reasoning", action="store_true")
    args = ap.parse_args()

    client = Client(load_key())
    system = (ROOT / "prompts" / "cleanup.md").read_text().replace("{mode}", args.mode)
    # warm the connection (TLS + DNS) so the first measurement is fair
    client.conn.connect()

    stt_times = {m: [] for m in args.stt}
    llm_times = {m: [] for m in args.llm}
    report = [f"# Bench {time.strftime('%Y-%m-%d %H:%M')} — mode `{args.mode}`\n"]
    cost = 0.0

    for f in args.files:
        fmt = f.suffix.lstrip(".").lower()
        audio = base64.b64encode(f.read_bytes()).decode()
        report.append(f"\n## {f.name} ({f.stat().st_size // 1024} KB)\n")
        transcripts = {}
        for m in args.stt:
            text, dt, info = stt(client, m, audio, fmt, args.language)
            if text is None:
                print(f"[stt] {m}: ERROR {info}", file=sys.stderr)
                report.append(f"- **{m}** ERROR `{json.dumps(info)[:200]}`\n")
                continue
            stt_times[m].append(dt)
            cost += float(info.get("cost") or 0)
            transcripts[m] = text
            print(f"[stt] {dt:5.2f}s  {m}")
            report.append(f"### STT {m} — {dt:.2f}s\n\n{text}\n")
        if not transcripts:
            continue
        # clean the transcript of the first STT model that worked
        base_model = next(iter(transcripts))
        base = transcripts[base_model]
        report.append(f"\n### Cleanup (input: {base_model})\n")
        for m in args.llm:
            for _ in range(args.repeat):
                text, dt, info = cleanup(client, m, system, base, not args.keep_reasoning)
                if text is None:
                    print(f"[llm] {m}: ERROR {info}", file=sys.stderr)
                    report.append(f"#### {m} ERROR\n\n`{json.dumps(info)[:300]}`\n")
                    break
                llm_times[m].append(dt)
                cost += float(info.get("cost") or 0)
                print(f"[llm] {dt:5.2f}s  {m} via {info.get('provider')}")
            else:
                report.append(f"#### {m} — {dt:.2f}s via {info.get('provider')}\n\n{text}\n")

    def table(title, times):
        rows = [f"\n## {title}\n", "| model | median s | max s | n |", "|---|---|---|---|"]
        for m, ts in sorted(times.items(), key=lambda kv: statistics.median(kv[1]) if kv[1] else 99):
            if ts:
                rows.append(f"| {m} | {statistics.median(ts):.2f} | {max(ts):.2f} | {len(ts)} |")
        return "\n".join(rows)

    summary = table("STT latency", stt_times) + "\n" + table("Cleanup latency", llm_times)
    summary += f"\n\nTotal cost of this run: ${cost:.5f}\n"
    report.insert(1, summary)
    out_dir = ROOT / "bench" / "results"
    out_dir.mkdir(parents=True, exist_ok=True)
    out = out_dir / f"{time.strftime('%Y%m%d-%H%M%S')}-{args.mode}.md"
    out.write_text("\n".join(report))
    print(summary)
    print(f"\nreport: {out}")


if __name__ == "__main__":
    main()
