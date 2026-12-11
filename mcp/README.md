# MCP-заглушки ИУС «BIM-Версии»

Учебные MCP-серверы на демо-данных (`stub_data/demo.json`). Описание и политика – в `manifest.json`.

```bash
pip install "mcp>=2"          # официальный Python SDK
python3 smoke_test.py         # запуск всех серверов по stdio и пробные вызовы
```

Подключение к настольному ИИ-клиенту (пример конфигурации):

```json
{"mcpServers": {"bim-versions": {"command": "python3", "args": ["<путь>/mcp/servers/versions_server.py"],
  "env": {"BIMV_MCP_CALLER": "assistant-bim-manager"}}}}
```

Журнал вызовов: `logs/tool-calls.jsonl`.
