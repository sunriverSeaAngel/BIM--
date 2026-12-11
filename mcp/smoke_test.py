"""Проверка MCP-заглушек настоящим MCP-клиентом по stdio: список инструментов и вызовы."""
import asyncio, json, os, pathlib, sys
from mcp.client.stdio import stdio_client, StdioServerParameters
from mcp.client.session import ClientSession

HERE = pathlib.Path(__file__).resolve().parent
XML = '<exchange><clash name="C-001"><element uid="e3f1-398115"/><element uid="kr-77"/></clash>' \
      '<clash name="C-002"><element uid="e3f1-401220"/><element uid="kr-12"/></clash>' \
      '<clash name="C-003"><element uid="ov-5"/><element uid="kr-9"/></clash></exchange>'
CALLS = {
    'versions_server.py': [('list_projects', {}), ('get_change_stats', {'model_id': 'AR_K2', 'from_version': 46, 'to_version': 48}),
                           ('get_changes', {'model_id': 'AR_K2', 'from_version': 46, 'to_version': 48, 'kind': 'удалён'}),
                           ('get_changes', {'model_id': 'НЕТ', 'from_version': 1, 'to_version': 2})],
    'tasks_server.py': [('propose_task_draft', {'to_discipline': 'ОВ', 'element_ids': ['e3f1-410951'], 'text': 'Удалено окно ОК-2 – проверить прибор', 'due': '2026-10-09'}),
                        ('propose_task_draft', {'to_discipline': 'XX', 'element_ids': ['e'], 'text': 't', 'due': 'd'})],
    'reports_server.py': [('request_report', {'code': 'R4', 'date_from': '2026-10-01', 'date_to': '2026-10-31'})],
    'clashes_server.py': [('classify_clashes', {'xml_text': XML})],
}


async def run(script, calls):
    env = dict(os.environ, BIMV_MCP_CALLER='smoke_test')
    params = StdioServerParameters(command=sys.executable, args=[str(HERE / 'servers' / script)], env=env, cwd=str(HERE / 'servers'))
    errlog = open(os.devnull, 'w')
    async with stdio_client(params, errlog=errlog) as (r, w):
        async with ClientSession(r, w) as s:
            await s.initialize()
            tools = await s.list_tools()
            print(f'\n== {script}: инструменты: {[t.name for t in tools.tools]}')
            for name, args in calls:
                res = await s.call_tool(name, args)
                text = ' '.join(getattr(c, 'text', '') for c in res.content).replace('\n', ' ')
                text = ' '.join(text.split())
                print(f'  {name}({json.dumps(args, ensure_ascii=False)[:70]}) -> {"ОШИБКА " if res.is_error else ""}{text[:160]}')


async def main():
    for script, calls in CALLS.items():
        await run(script, calls)

asyncio.run(main())
