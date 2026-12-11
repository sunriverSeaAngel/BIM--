"""MCP-заглушка bim-versions: только чтение версий, изменений, статистики и истории элементов."""
from mcp.server.mcpserver import MCPServer
from common import DATA, log_call, check_model

server = MCPServer(name='bim-versions', version='0.1.0',
                   instructions='Только чтение. Возвращает агрегаты и идентификаторы элементов; '
                                'файлы моделей, геометрию и текстовые значения параметров не отдаёт.')


@server.tool()
def list_projects() -> list[dict]:
    """Список объектов и моделей, подключённых к ИУС «BIM-Версии»."""
    res = [{'id': p['id'], 'name': p['name'], 'models': [m['id'] for m in p['models']]} for p in DATA['projects']]
    log_call('bim-versions', 'list_projects', {}, f'{len(res)} объект(ов)')
    return res


@server.tool()
def list_versions(model_id: str) -> list[dict]:
    """Опубликованные версии модели: номер, время, роль автора, статус."""
    check_model(model_id)
    res = DATA['versions'].get(model_id, [])
    log_call('bim-versions', 'list_versions', {'model_id': model_id}, f'{len(res)} верс.')
    return res


@server.tool()
def get_change_stats(model_id: str, from_version: int, to_version: int) -> dict:
    """Статистика изменений между версиями и найденные шаблоны повторяющихся действий (считает ядро, не ИИ)."""
    check_model(model_id)
    key = f'{model_id}:{from_version}-{to_version}'
    res = DATA['stats'].get(key)
    if res is None:
        raise ValueError(f'Нет статистики для {key} (в заглушке есть только AR_K2:46-48)')
    log_call('bim-versions', 'get_change_stats', {'model_id': model_id, 'from': from_version, 'to': to_version}, 'ok')
    return res


@server.tool()
def get_changes(model_id: str, from_version: int, to_version: int, kind: str | None = None, limit: int = 50) -> list[dict]:
    """Список изменённых элементов (UniqueId, имя, категория, вид изменения, изменённые атрибуты)."""
    check_model(model_id)
    if kind not in (None, 'добавлен', 'удалён', 'изменён'):
        raise ValueError('kind: добавлен | удалён | изменён')
    limit = max(1, min(limit, 500))
    rows = DATA['changes'].get(f'{model_id}:{from_version}-{to_version}', [])
    rows = [r for r in rows if kind is None or r['kind'] == kind][:limit]
    log_call('bim-versions', 'get_changes', {'model_id': model_id, 'kind': kind, 'limit': limit}, f'{len(rows)} изм.')
    return rows


@server.tool()
def get_element_history(unique_id: str) -> list[dict]:
    """История элемента по версиям (отчёт R3)."""
    res = DATA['history'].get(unique_id, [])
    log_call('bim-versions', 'get_element_history', {'unique_id': unique_id}, f'{len(res)} зап.')
    return res


if __name__ == '__main__':
    server.run()
