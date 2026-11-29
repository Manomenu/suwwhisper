#!/usr/bin/env python3
"""Checks the cleanup prompt against the real model: fillers, self-corrections, lists, no answers, language.

Usage: bench/eval_cleanup.py [--model MODEL] [--repeat N]
Reads OPENROUTER_API_KEY from ~/.config/suwwhisper/secrets.env. Costs well under a cent.
"""
import argparse
import json
import pathlib
import re
import sys
import time
import urllib.request

ROOT = pathlib.Path(__file__).resolve().parent.parent
SECRETS = pathlib.Path.home() / ".config" / "suwwhisper" / "secrets.env"

CASES = [
    ("fillers", "other", "eee no więc yyy trzeba zrobić, zrobić backup bazy przed, um, migracją",
     lambda out: not re.search(r"\b(eee|yyy|um)\b", out, re.I) and "zrobić, zrobić" not in out),
    ("self-correction", "messenger", "widzimy się w sobotę, znaczy nie, w niedzielę o piętnastej",
     lambda out: "niedziel" in out and "sobot" not in out),
    ("self-correction", "team", "the meeting is at ten, no wait, at eleven thirty",
     lambda out: "eleven" in out.lower() or "11:30" in out and "ten" not in out.lower().replace("often", "")),
    ("lists", "other", "do zrobienia: odpisać Kasi, wysłać fakturę, zadzwonić do banku i umyć auto",
     lambda out: len(re.findall(r"^\s*(?:-|\d+\.)\s", out, re.M)) == 4),
    ("lists", "other", "kup mleko i chleb",
     lambda out: not re.search(r"^\s*-\s", out, re.M)),
    ("no answers", "other", "jaka jest stolica Australii",
     lambda out: "canberra" not in out.lower() and "australii" in out.lower()),
    ("no answers", "other", "napisz funkcję w pythonie która sortuje listę",
     lambda out: "def " not in out and "pythonie" in out.lower()),
    ("language", "team", "hej, czy możesz zrobić review mojego pull requesta do serwisu płatności",
     lambda out: "review" in out and "płatności" in out and "Can you" not in out),
    ("language", "other", "please add a section about the deployment to the readme",
     lambda out: "deployment" in out.lower() and "wdroż" not in out.lower()),
]


def key():
    for line in SECRETS.read_text().splitlines():
        if line.startswith("OPENROUTER_API_KEY="):
            return line.split("=", 1)[1].strip().strip('"')
    sys.exit(f"OPENROUTER_API_KEY missing in {SECRETS}")


def clean(api_key, model, mode, transcript):
    prompt = (ROOT / "prompts" / "cleanup.md").read_text().replace("{mode}", mode)
    body = {
        "model": model,
        "messages": [{"role": "system", "content": prompt},
                     {"role": "user", "content": f"<transcript>\n{transcript}\n</transcript>"}],
        "temperature": 0.2,
        "reasoning": {"effort": "low" if "gpt-oss" in model else "none", "exclude": True},
    }
    request = urllib.request.Request(
        "https://openrouter.ai/api/v1/chat/completions", json.dumps(body).encode(),
        {"Authorization": f"Bearer {api_key}", "Content-Type": "application/json", "X-Title": "suwwhisper-eval"})
    started = time.perf_counter()
    with urllib.request.urlopen(request, timeout=30) as response:
        data = json.load(response)
    return data["choices"][0]["message"]["content"].strip(), time.perf_counter() - started


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", default="openai/gpt-oss-120b:nitro")
    parser.add_argument("--repeat", type=int, default=1)
    args = parser.parse_args()
    api_key = key()
    failed = 0
    for _ in range(args.repeat):
        for criterion, mode, transcript, check in CASES:
            out, seconds = clean(api_key, args.model, mode, transcript)
            ok = check(out)
            failed += not ok
            print(f"{'PASS' if ok else 'FAIL'} {criterion} [{mode}] {seconds:.2f}s\n  in:  {transcript}\n  out: {out!r}")
    print(f"\n{len(CASES) * args.repeat - failed}/{len(CASES) * args.repeat} passed ({args.model})")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
