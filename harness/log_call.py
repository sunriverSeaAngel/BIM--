#!/usr/bin/env python3
"""Журнал вызовов инструментов агента (хук PostToolUse): одна строка JSONL на вызов, только дописывание."""
import datetime, hashlib, json, pathlib, sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
LOG = ROOT / 'harness' / 'logs' / 'tool-calls.jsonl'


def main():
    ev = json.load(sys.stdin)
    inp = ev.get('tool_input', {})
    target = inp.get('file_path') or inp.get('command', '')
    body = inp.get('content') or inp.get('new_string') or ''
    out = ev.get('tool_response', '')
    LOG.parent.mkdir(parents=True, exist_ok=True)
    n = sum(1 for _ in LOG.open(encoding='utf-8')) if LOG.exists() else 0
    rec = {
        'n': n + 1,
        'ts': datetime.datetime.now().isoformat(timespec='seconds'),
        'gate': ev.get('gate', ''),
        'tool': ev.get('tool_name'),
        'target': str(target)[:160],
        'decision': ev.get('decision', 'allowed'),
        'exit_code': ev.get('exit_code'),
        'content_sha256': hashlib.sha256(body.encode()).hexdigest()[:16] if body else None,
        'output_head': str(out)[:200],
        'note': ev.get('note', ''),
    }
    with LOG.open('a', encoding='utf-8') as f:
        f.write(json.dumps(rec, ensure_ascii=False) + '\n')


if __name__ == '__main__':
    main()
