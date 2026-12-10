"""Генерация HTML-макетов окон плагина «BIM-Версии» и их рендер в PNG (headless Chrome)."""
import pathlib, sys
from playwright.sync_api import sync_playwright

D = pathlib.Path(__file__).parent
CSS = (D / 'base.css').read_text(encoding='utf-8')

def av(ini, color):
    return f'<span class="av" style="background:{color}">{ini}</span>'
PET, SID, AXM, KIM = av('ПИ', '#4a6f9a'), av('СЕ', '#9a4a72'), av('АР', '#5a7a3a'), av('КМ', '#8a7a5a')

def frame(tabs_active, center, right, left=None, overlay=''):
    tabs = ['Журнал событий', 'По элементам', 'По параметрам', 'Статистика', 'Сводка ИИ', 'Журнал решений ИИ']
    th = ''.join(f'<div class="{"on " if t == tabs_active else ""}{"ai" if "ИИ" in t else ""}">{t}</div>' for t in tabs)
    left = left or f'''
      <h5>Тип события</h5>
      <div class="cb"><i></i><span class="bar c-new"></span>Созданы<em>24</em></div>
      <div class="cb"><i></i><span class="bar c-chg"></span>Изменены<em>61</em></div>
      <div class="cb"><i></i><span class="bar c-del"></span>Удалены<em>7</em></div>
      <div class="cb"><i></i><span class="bar c-par"></span>Параметры заполнены<em>112</em></div>
      <div class="cb"><i></i><span class="bar c-par2"></span>Параметры добавлены<em>3</em></div>
      <div class="cb"><i></i><span class="bar c-par3"></span>Параметры удалены<em>1</em></div>
      <h5>Вид изменения</h5>
      <span class="chip">Типоразмер</span><span class="chip">Семейство</span><span class="chip">Перемещение</span><span class="chip">Поворот</span><span class="chip">Высота</span><span class="chip">Геометрия</span>
      <h5>Участники</h5>
      <div class="cb"><i></i>{PET}Петров И. В.<em>38</em></div>
      <div class="cb"><i></i>{SID}Сидорова Е. А.<em>29</em></div>
      <div class="cb"><i></i>{AXM}Ахмедов Р. Ш.<em>131</em></div>
      <div class="cb"><i style="background:#fff;border:1px solid #b5bec8"></i>{KIM}Ким М. О.<em>0</em></div>
      <h5>Категории</h5>
      <span class="chip">Окна</span><span class="chip">Двери</span><span class="chip">Стены</span><span class="chip">Колонны</span><span class="chip">Перекрытия</span><span class="chip">Помещения</span>
      <h5>Период</h5>
      <div class="cmp" style="background:#fff">04.10.2026 &nbsp;—&nbsp; 05.10.2026</div>'''
    return f'''<!doctype html><html><head><meta charset="utf-8"><style>{CSS}</style></head><body>
<div class="win">
  <div class="title"><b>BIM-Версии</b><span>надстройка для Autodesk Revit 2025</span><div class="dots"><i></i><i></i><i></i></div></div>
  <div class="top">
    <div class="proj"><b>ЖК «Северный», корпус 2</b><small>AR_K2_Central.rvt, рабочий набор «Архитектура»</small></div>
    <div class="cmp">Сравнить <span class="v">Версия 46 <small>4 окт, 18:10</small></span> → <span class="v">Версия 48 <small>сейчас</small></span></div>
    <div class="search">🔍 ID элемента, параметр или участник</div>
    <span class="btn">Экспорт отчёта</span>
  </div>
  <div class="main">
    <div class="left">{left}</div>
    <div class="center"><div class="tabs">{th}</div>{center}</div>
    <div class="right">{right}</div>
  </div>
  <div class="status"><span class="g">● Отслеживание включено</span><span>Последняя синхронизация: 16:48</span><span>Версий в хранилище: 48</span><span class="r">ИИ-сводка: включена · внешний сервис · только агрегаты</span></div>
  {overlay}
</div></body></html>'''

# ---------- M1: сводка ИИ (черновик) ----------
SUMMARY_CENTER = '''
<div style="padding:14px 18px;overflow:hidden;display:flex;flex-direction:column;gap:10px;flex:1">
  <div style="display:flex;align-items:center;gap:8px;flex-wrap:nowrap">
    <span class="badge b-ai">✦ Предложено ИИ · черновик</span>
    <span class="badge b-ok">✓ 14 из 14 чисел совпадают со статистикой</span>
    <span class="muted" style="margin-left:auto;white-space:nowrap">16:49 · за 6 с</span>
  </div>
  <div class="card">
    <div style="font-weight:600;font-size:13px;margin-bottom:6px">Кратко</div>
    <div style="line-height:1.6">За три синхронизации (версии 46 → 48) в модели АР <span class="num">создано 24</span>, <span class="num">изменено 61</span> и <span class="num">удалено 7</span> элементов, у <span class="num">112</span> элементов заполнены параметры.
    Больше всего событий у участника <b>Ахмедов Р. Ш.</b> – <span class="num">131</span>, почти все – заполнение параметров вручную.
    Геометрию меняли в основном окна и двери на уровнях 1–2: <span class="num">31</span> перемещение и <span class="num">9</span> замен типоразмера.</div>
  </div>
  <div class="card">
    <div style="font-weight:600;font-size:13px;margin-bottom:6px">Что важно смежникам</div>
    <div style="line-height:1.7">
      <span class="badge b-gray">КР</span> Колонна К-4 перемещена на <span class="num">250 мм</span> по X и повёрнута на 90° – проверить армирование и опирание.<br>
      <span class="badge b-gray">ОВ</span> Окно ОК-2 на оси Б/4 удалено – проверить отопительный прибор под окном.<br>
      <span class="badge b-gray">КР</span> Стена наружная 640 смещена на <span class="num">370 мм</span> – проверить консоль перекрытия.
    </div>
  </div>
  <div class="card" style="padding:10px 0 4px">
    <div style="font-weight:600;font-size:13px;margin:0 14px 4px">Повторяющиеся действия – где ускорить работу плагином</div>
    <table class="t">
      <tr><th style="padding-left:14px">Действие (найдено ядром)</th><th>Сколько</th><th>Кто</th><th>Предложение ИИ</th><th>Экономия</th><th></th></tr>
      <tr><td style="padding-left:14px">Заполнение ADSK_Марка у окон по типоразмеру</td><td><b>64</b> за 14 дн.</td><td>3 участника</td><td>Плагин: марка из типоразмера автоматически</td><td>~1,2 ч/нед</td><td><span class="btn" style="padding:3px 8px">Рассмотреть</span></td></tr>
      <tr><td style="padding-left:14px">Ввод «Предел огнестойкости» у дверей вручную</td><td><b>46</b></td><td>2 участника</td><td>Правило в BIM-стандарте и автозаполнение по семейству</td><td>~0,7 ч/нед</td><td><span class="btn" style="padding:3px 8px">Рассмотреть</span></td></tr>
      <tr><td style="padding-left:14px">Замена семейства окна по одному элементу</td><td><b>9</b></td><td>1 участник</td><td>Пакетная замена семейств по фильтру</td><td>~0,3 ч/нед</td><td><span class="btn" style="padding:3px 8px">Рассмотреть</span></td></tr>
    </table>
  </div>
  <div style="margin-top:auto;display:flex;gap:8px;align-items:center">
    <span class="muted">Пока сводка не принята, она не сохраняется в версию и отчёты.</span>
    <span class="btn no" style="margin-left:auto">Отклонить</span><span class="btn">Править текст</span><span class="btn pri">Принять сводку</span>
  </div>
</div>'''
SUMMARY_RIGHT = '''
<h3>Основа сводки</h3><div class="muted" style="margin-bottom:12px">Статистика ядра, без ИИ</div>
<table class="t">
<tr><td><span class="cb"><span class="bar c-new"></span>Созданы</span></td><td style="text-align:right"><b>24</b></td></tr>
<tr><td><span class="cb"><span class="bar c-chg"></span>Изменены</span></td><td style="text-align:right"><b>61</b></td></tr>
<tr><td><span class="cb"><span class="bar c-del"></span>Удалены</span></td><td style="text-align:right"><b>7</b></td></tr>
<tr><td><span class="cb"><span class="bar c-par"></span>Параметры заполнены</span></td><td style="text-align:right"><b>112</b></td></tr>
<tr><td>Шаблонов повтора найдено</td><td style="text-align:right"><b>3</b></td></tr>
</table>
<div style="font-weight:600;margin:16px 0 6px">Что отправлено в ИИ</div>
<div style="line-height:1.6">✓ число событий по видам и категориям<br>✓ параметры и шаблоны повторов<br>✓ роли участников (без ФИО в запросе)</div>
<div style="font-weight:600;margin:12px 0 6px">Что не отправлялось</div>
<div class="muted" style="line-height:1.6">✕ файлы и геометрия модели<br>✕ имена файлов и проектов<br>✕ текстовые значения параметров</div>
<div class="card" style="margin-top:14px;background:#f8f9fb">Каждое число в тексте ведёт на события в журнале: нажмите на него, чтобы проверить.</div>
<div style="margin-top:auto;display:flex;flex-direction:column;gap:8px">
<span class="btn" style="text-align:center">Показать сводку без ИИ</span>
<span class="btn" style="text-align:center">Открыть журнал решений ИИ</span></div>'''

# ---------- M2: подтверждение ----------
MODAL = '''<div class="overlay"></div>
<div class="modal">
  <span class="x">✕</span>
  <div class="hd"><span class="badge b-ai">✦ Агент предлагает – вы решаете</span><h2 style="margin-top:6px">Рекомендация: плагин «Марка из типоразмера»</h2><p>Ничего в модели не изменится. После подтверждения рекомендация попадёт в список идей автоматизации BIM-менеджера и в отчёт R2.</p></div>
  <div style="display:flex">
    <div style="flex:1.25;padding:16px 22px;border-right:1px solid #e3e7ec;line-height:1.6">
      <div style="font-weight:600;margin-bottom:4px">Что предлагает ИИ</div>
      <div class="card" style="background:#faf7fd;border-color:#e2d6f1">За 14 дней марку ADSK_Марка у окон вручную заполняли <span class="num">64</span> раза три участника. Значение однозначно следует из типоразмера (совпадение 64 из 64). Предлагаю плагин, который заполняет марку автоматически при смене типоразмера. Ожидаемая экономия – около 1,2 ч в неделю.</div>
      <div style="font-weight:600;margin:12px 0 4px">Как это проверено</div>
      <div>✓ Число 64 совпадает со статистикой ядра<br>✓ Шаблон повтора P-03 найден ядром, а не ИИ: «параметр = функция(типоразмер)», 64 из 64<br>✓ Экономия посчитана по формуле: 64 события × ~45 с ÷ 2 недели</div>
      <div style="margin-top:8px"><span class="btn" style="padding:4px 10px">Открыть 64 события в журнале</span> <span class="btn" style="padding:4px 10px">Выбрать 18 окон в модели</span></div>
    </div>
    <div style="flex:1;padding:16px 22px;line-height:1.6">
      <div style="font-weight:600;margin-bottom:6px">Ваше решение</div>
      <div class="cb"><span style="width:12px;height:12px;border-radius:50%;border:4px solid #2f5375;display:inline-block"></span>Принять как есть</div>
      <div class="cb"><span style="width:12px;height:12px;border-radius:50%;border:1px solid #9aa4ae;display:inline-block"></span>Принять с правкой</div>
      <div class="cb"><span style="width:12px;height:12px;border-radius:50%;border:1px solid #9aa4ae;display:inline-block"></span>Отклонить</div>
      <div style="font-weight:600;margin:12px 0 4px">Кому передать</div>
      <div class="cmp" style="background:#fff">{KIM} Ким М. О. – BIM-менеджер ▾</div>
      <div style="font-weight:600;margin:12px 0 4px">Комментарий</div>
      <div class="cmp" style="background:#fff;height:62px;align-items:flex-start;color:#6b7784">Добавить в план плагинов на январь.</div>
    </div>
  </div>
  <div class="ft"><span class="muted">Решение будет записано в журнал решений ИИ от имени <b style="color:#1d2733">Ахмедов Р. Ш.</b> (BIM-координатор)</span>
  <span class="btn" style="margin-left:auto">Отмена</span><span class="btn pri">Подтвердить решение</span></div>
</div>'''.replace('{KIM}', KIM)

# ---------- M3: журнал решений ----------
def row(t, who, what, chk, dec, com):
    return f'<tr><td class="muted">{t}</td><td class="av-n">{who}</td><td>{what}</td><td>{chk}</td><td>{dec}</td><td class="muted">{com}</td></tr>'
OKc = '<span class="badge b-ok">✓ числа сходятся</span>'
LOG_CENTER = '''<div style="padding:10px 18px;flex:1;overflow:hidden">
<div style="display:flex;gap:8px;align-items:center;margin-bottom:8px"><span class="muted">Все предложения ИИ и решения людей. Журнал только дописывается, записи нельзя изменить или удалить.</span><span class="btn" style="margin-left:auto">Экспорт в Excel</span></div>
<table class="t">
<tr><th>Время</th><th>Кто решал</th><th>Что предложил ИИ</th><th>Проверка</th><th>Решение</th><th>Комментарий</th></tr>''' + ''.join([
    row('05.10 16:52', f'{AXM}Ахмедов Р. Ш.', 'Рекомендация: плагин «Марка из типоразмера» (P-03, 64 события)', OKc, '<span class="badge b-ok">Принято</span>', 'добавить в план на январь'),
    row('05.10 16:50', f'{AXM}Ахмедов Р. Ш.', 'Сводка версий 46 → 48', OKc, '<span class="badge b-warn">Принято с правкой</span>', 'уточнено про консоль перекрытия'),
    row('05.10 16:51', f'{AXM}Ахмедов Р. Ш.', 'Рекомендация: пакетная замена семейств (P-07, 9 событий)', OKc, '<span class="badge b-no">Отклонено</span>', 'разовая замена, не повторится'),
    row('04.10 18:14', f'{PET}Петров И. В.', 'Сводка версий 45 → 46', '<span class="badge b-no">✕ число 58 ≠ 61</span>', '<span class="badge b-gray">Отклонено проверкой</span>', 'показана сводка без ИИ'),
    row('04.10 18:13', f'{PET}Петров И. В.', 'Сводка версий 45 → 46 (без ИИ)', '<span class="badge b-gray">шаблон</span>', '<span class="badge b-ok">Принято</span>', ''),
    row('03.10 12:05', f'{SID}Сидорова Е. А.', 'Рекомендация: правило «Предел огнестойкости» (P-05, 46 событий)', OKc, '<span class="badge b-ok">Принято</span>', 'передано Ким М. О.'),
    row('02.10 17:40', f'{SID}Сидорова Е. А.', 'Сводка версий 43 → 44', '<span class="badge b-gray">ИИ недоступен</span>', '<span class="badge b-gray">Сводка без ИИ</span>', 'таймаут 15 с'),
    row('01.10 10:12', f'{AXM}Ахмедов Р. Ш.', 'Сводка версий 42 → 43', OKc, '<span class="badge b-ok">Принято</span>', ''),
]) + '</table></div>'
LOG_RIGHT = '''<h3>Качество ИИ-сводки</h3><div class="muted" style="margin-bottom:12px">за 30 дней · 54 предложения</div>
<table class="t">
<tr><td>Принято без правок</td><td style="text-align:right"><b>71%</b></td><td class="muted">цель ≥70%</td></tr>
<tr><td>Принято с правкой</td><td style="text-align:right"><b>17%</b></td><td></td></tr>
<tr><td>Отклонено человеком</td><td style="text-align:right"><b>6%</b></td><td></td></tr>
<tr><td>Отклонено проверкой</td><td style="text-align:right"><b>6%</b></td><td class="muted">цель ≤10%</td></tr>
<tr><td>Ложных чисел в принятых</td><td style="text-align:right"><b>0</b></td><td class="muted">цель 0</td></tr>
</table>
<div style="font-weight:600;margin:16px 0 6px">Рекомендации в работе</div>
<div class="card" style="line-height:1.6">P-03 Марка из типоразмера – <span class="badge b-ok">в плане</span><br>P-05 Предел огнестойкости – <span class="badge b-warn">у BIM-менеджера</span></div>
<div class="card" style="margin-top:12px;background:#f8f9fb;line-height:1.5">Каждая запись хранит: время, пользователя, версии, хэш запроса к ИИ, ответ, результат проверки и решение. Файл: <b>_log/ai-decisions.jsonl</b></div>'''

# ---------- M4: без ИИ ----------
FALLBACK_CENTER = '''<div style="padding:14px 18px;display:flex;flex-direction:column;gap:10px;flex:1">
<div class="card" style="background:#fdf6e9;border-color:#f0d9a8;display:flex;gap:10px;align-items:center">
<span class="badge b-warn">без ИИ</span><span>ИИ-сервис не ответил за 15 с. Показана сводка по шаблону: все данные посчитаны плагином, работа не прерывается.</span><span class="btn" style="margin-left:auto">Повторить с ИИ</span></div>
<div class="card" style="line-height:1.7"><div style="font-weight:600;font-size:13px;margin-bottom:4px">Сводка версий 46 → 48 (шаблон)</div>
Создано: <b>24</b> · Изменено: <b>61</b> · Удалено: <b>7</b> · Параметры заполнены: <b>112</b><br>
Больше всего событий: Ахмедов Р. Ш. – <b>131</b>, Петров И. В. – <b>38</b>, Сидорова Е. А. – <b>29</b><br>
Затронуты смежные разделы: <b>КР</b> (колонна К-4, стена наружная 640), <b>ОВ</b> (окно ОК-2)</div>
<div class="card" style="padding:10px 0 4px"><div style="font-weight:600;font-size:13px;margin:0 14px 4px">Повторяющиеся действия (найдены ядром)</div>
<table class="t"><tr><th style="padding-left:14px">Шаблон</th><th>Сколько</th><th>Кто</th><th>Типовое решение из справочника</th></tr>
<tr><td style="padding-left:14px">P-03 параметр = функция(типоразмер): ADSK_Марка</td><td><b>64</b></td><td>3</td><td>автозаполнение параметра по типу</td></tr>
<tr><td style="padding-left:14px">P-05 ручной ввод одного значения: Предел огнестойкости</td><td><b>46</b></td><td>2</td><td>правило BIM-стандарта</td></tr>
<tr><td style="padding-left:14px">P-07 замена семейства по одному элементу</td><td><b>9</b></td><td>1</td><td>пакетная замена</td></tr></table></div>
<div style="margin-top:auto;display:flex;gap:8px"><span class="btn" style="margin-left:auto">Отклонить</span><span class="btn pri">Принять сводку</span></div></div>'''

pages = {
    'M1_ai_summary': frame('Сводка ИИ', SUMMARY_CENTER, SUMMARY_RIGHT),
    'M2_confirm': frame('Сводка ИИ', SUMMARY_CENTER, SUMMARY_RIGHT, overlay=MODAL),
    'M3_decisions_log': frame('Журнал решений ИИ', LOG_CENTER, LOG_RIGHT),
    'M4_fallback': frame('Сводка ИИ', FALLBACK_CENTER, SUMMARY_RIGHT.replace('Что отправлено в ИИ', 'Что было бы отправлено в ИИ')),
}
with sync_playwright() as p:
    b = p.chromium.launch(executable_path='/usr/bin/google-chrome', args=['--no-sandbox'])
    pg = b.new_page(viewport={'width': 1280, 'height': 832}, device_scale_factor=2)
    for name, html in pages.items():
        (D / f'{name}.html').write_text(html, encoding='utf-8')
        pg.set_content(html); pg.wait_for_timeout(200)
        pg.screenshot(path=str(D / f'{name}.png'))
    b.close()
print('ok', list(pages))
