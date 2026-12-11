#!/usr/bin/env python3
"""Guardrail harness: проверка действия агента ДО выполнения.

Вход – JSON на stdin в формате хука PreToolUse: {"tool_name": ..., "tool_input": {...}}.
Код выхода 0 – разрешено, 2 – запрещено (причина в stderr; агент получает её как обратную связь).
"""
import json, os, pathlib, sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
POLICY = json.loads((ROOT / 'harness' / 'policy.json').read_text(encoding='utf-8'))
LOGDIR = ROOT / 'harness' / 'logs'


def deny(msg):
    print(f'ЗАПРЕЩЕНО guardrail: {msg}', file=sys.stderr)
    sys.exit(2)


def rel(p):
    p = pathlib.Path(p)
    p = (ROOT / p).resolve() if not p.is_absolute() else p.resolve()
    try:
        return p.relative_to(ROOT).as_posix()
    except ValueError:
        deny(f'путь вне репозитория: {p}')


def main():
    ev = json.load(sys.stdin)
    tool, inp = ev.get('tool_name'), ev.get('tool_input', {})
    # лимит числа вызовов
    n = 0
    log = LOGDIR / 'tool-calls.jsonl'
    if log.exists():
        n = sum(1 for _ in log.open(encoding='utf-8'))
    if n >= POLICY['max_tool_calls']:
        deny(f'исчерпан лимит вызовов ({POLICY["max_tool_calls"]}); нужен human-gate')
    if tool in ('Write', 'Edit'):
        path = rel(inp['file_path'])
        if any(path.startswith(d) for d in POLICY['write_deny']):
            deny(f'запись в защищённый путь {path}')
        if not any(path.startswith(a) for a in POLICY['write_allow']):
            deny(f'путь {path} не входит в разрешённые для записи')
        content = inp.get('content') or inp.get('new_string') or ''
        if len(content.encode()) > POLICY['max_file_bytes']:
            deny('файл больше лимита')
        if path.endswith('.cs'):
            bad = [s for s in POLICY['code_deny_substrings'] if s in content]
            if bad:
                deny(f'в коде запрещённые API: {bad}')
    elif tool == 'Bash':
        cmd = inp['command'].strip()
        bad = [s for s in POLICY['bash_deny_substrings'] if s in cmd]
        if bad:
            deny(f'запрещённая команда: {bad}')
        if not any(cmd.startswith(p) for p in POLICY['bash_allow_prefixes']):
            deny(f'команда не из разрешённого списка: {cmd[:60]}')
    else:
        deny(f'инструмент {tool} не разрешён в этой задаче')
    sys.exit(0)


if __name__ == '__main__':
    main()
