"""Общие функции учебных MCP-заглушек ИУС «BIM-Версии»: демо-данные и журнал вызовов."""
import hashlib, json, os, pathlib, datetime

ROOT = pathlib.Path(__file__).resolve().parent.parent
DATA = json.loads((ROOT / 'stub_data' / 'demo.json').read_text(encoding='utf-8'))
LOG = pathlib.Path(os.environ.get('BIMV_MCP_LOG', ROOT / 'logs' / 'tool-calls.jsonl'))


def log_call(server: str, tool: str, args: dict, result_summary: str) -> None:
    """Каждый вызов инструмента дописывается в журнал (только дописывание, без значений параметров модели)."""
    LOG.parent.mkdir(parents=True, exist_ok=True)
    rec = {
        'ts': datetime.datetime.now().isoformat(timespec='seconds'),
        'server': server,
        'tool': tool,
        'args_sha256': hashlib.sha256(json.dumps(args, ensure_ascii=False, sort_keys=True).encode()).hexdigest()[:16],
        'args_keys': sorted(args),
        'caller': os.environ.get('BIMV_MCP_CALLER', 'unknown'),
        'result': result_summary,
    }
    with LOG.open('a', encoding='utf-8') as f:
        f.write(json.dumps(rec, ensure_ascii=False) + '\n')


def check_model(model_id: str) -> None:
    known = {m['id'] for p in DATA['projects'] for m in p['models']}
    if model_id not in known:
        raise ValueError(f'Неизвестная модель: {model_id}')
