"""MCP-заглушка bim-clashes: разбор XML-отчёта Navisworks и пометка коллизий от изменений без задания (EARS-13)."""
import xml.etree.ElementTree as ET
from mcp.server.mcpserver import MCPServer
from common import DATA, log_call

server = MCPServer(name='bim-clashes', version='0.1.0', instructions='Разбор отчёта коллизий. Ничего не записывает.')
MAX_XML = 2_000_000  # байт


@server.tool()
def classify_clashes(xml_text: str, model_id: str = 'AR_K2', from_version: int = 46, to_version: int = 48) -> list[dict]:
    """Прочитать коллизии из XML Navisworks (<clash name> с двумя <element uid>) и пометить вызванные изменениями без задания."""
    if len(xml_text.encode()) > MAX_XML:
        raise ValueError('Отчёт больше 2 МБ')
    if '<!DOCTYPE' in xml_text or '<!ENTITY' in xml_text:
        raise ValueError('DTD и сущности в XML запрещены')
    changed = {c['unique_id'] for c in DATA['changes'].get(f'{model_id}:{from_version}-{to_version}', [])}
    tasked = {e for t in DATA['tasks'] for e in t['about']}
    out = []
    for cl in ET.fromstring(xml_text).iter('clash'):
        uids = [e.get('uid') for e in cl.iter('element')]
        unagreed = any(u in changed and u not in tasked for u in uids)
        out.append({'clash': cl.get('name'), 'elements': uids, 'unagreed_change': unagreed})
    log_call('bim-clashes', 'classify_clashes', {'model_id': model_id, 'n': len(out)},
             f'{sum(o["unagreed_change"] for o in out)} из {len(out)} помечено')
    return out


if __name__ == '__main__':
    server.run()
