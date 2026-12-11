"""MCP-заглушка bim-tasks: чтение заданий и только ПРЕДЛОЖЕНИЕ черновика задания.

Утвердить задание агент не может: такого инструмента нет. Черновик появляется в окне плагина
со статусом «Предложено», выдаёт задание только человек (constitution, принцип IX).
"""
import itertools
from mcp.server.mcpserver import MCPServer
from common import DATA, log_call

server = MCPServer(name='bim-tasks', version='0.1.0',
                   instructions='Чтение заданий и создание черновиков. Выдать или закрыть задание может только человек в плагине.')
_draft_no = itertools.count(1)
DISCIPLINES = {'АР', 'КР', 'ОВ', 'ВК', 'ЭОМ', 'СС'}


@server.tool()
def list_tasks(status: str | None = None) -> list[dict]:
    """Задания смежникам (фильтр по статусу: Выдано, В работе, Просрочено, Исполнено, Закрыто)."""
    res = [t for t in DATA['tasks'] if status is None or t['status'] == status]
    log_call('bim-tasks', 'list_tasks', {'status': status}, f'{len(res)} зад.')
    return res


@server.tool()
def propose_task_draft(to_discipline: str, element_ids: list[str], text: str, due: str) -> dict:
    """Предложить черновик задания смежнику. Возвращает черновик со статусом «Предложено»; выдаёт задание человек."""
    if to_discipline not in DISCIPLINES:
        raise ValueError(f'Раздел должен быть одним из {sorted(DISCIPLINES)}')
    if not element_ids or len(element_ids) > 200:
        raise ValueError('Нужно от 1 до 200 элементов')
    if len(text) > 1000:
        raise ValueError('Текст задания не длиннее 1000 символов')
    draft = {'id': f'DRAFT-{next(_draft_no):03d}', 'to': to_discipline, 'about': element_ids, 'text': text, 'due': due,
             'status': 'Предложено (ожидает подтверждения человеком)'}
    log_call('bim-tasks', 'propose_task_draft', {'to': to_discipline, 'n_elements': len(element_ids), 'due': due}, draft['id'])
    return draft


if __name__ == '__main__':
    server.run()
