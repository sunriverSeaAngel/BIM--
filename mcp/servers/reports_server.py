"""MCP-заглушка bim-reports: описание и заказ отчётов R1–R7 (файл формирует плагин)."""
from mcp.server.mcpserver import MCPServer
from common import log_call

server = MCPServer(name='bim-reports', version='0.1.0', instructions='Описание отчётов и постановка в очередь формирования.')
REPORTS = {
    'R1': 'Изменения между версиями по категориям и видам',
    'R2': 'Число изменений по объектам, разделам, авторам',
    'R3': 'История элемента',
    'R4': 'Задания смежникам со статусом и просрочкой',
    'R5': 'Доля публикаций, не прошедших проверку, по разделам',
    'R6': 'Коллизии от несогласованных изменений',
    'R7': 'Извещения за период',
}


@server.tool()
def list_reports() -> dict:
    """Перечень отчётов R1–R7."""
    log_call('bim-reports', 'list_reports', {}, '7')
    return REPORTS


@server.tool()
def request_report(code: str, date_from: str, date_to: str) -> dict:
    """Поставить отчёт в очередь. Заглушка: возвращает будущий путь файла Excel в папке reports/."""
    if code not in REPORTS:
        raise ValueError(f'Код отчёта: {", ".join(REPORTS)}')
    path = f'<Объект>/_shared/reports/{code}_{date_from}_{date_to}.xlsx'
    log_call('bim-reports', 'request_report', {'code': code, 'from': date_from, 'to': date_to}, path)
    return {'code': code, 'title': REPORTS[code], 'status': 'в очереди (заглушка)', 'path': path}


if __name__ == '__main__':
    server.run()
