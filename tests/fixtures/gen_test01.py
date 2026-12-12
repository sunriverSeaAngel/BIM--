#!/usr/bin/env python3
"""Генератор эталонного набора ТЕСТ-01 (модель АР, 20 000 элементов).

Генератор сам вносит изменения между версиями 46 и 48 и записывает их в expected.json.
Эталон не зависит от проверяемого кода ядра (оракул теста).
"""
import json, pathlib, random

OUT = pathlib.Path(__file__).resolve().parent / 'TEST-01'
N, ADD, DEL, MOD = 20_000, 120, 35, 410
CATS = {
    'Окна': ('ОК_Одностворчатое', ['900 × 1500', '1200 × 1500', '1500 × 1500']),
    'Двери': ('ДГ_21-9', ['ДГ 21-9', 'ДГ 21-10', 'ДО 21-9']),
    'Стены': ('Базовая стена', ['Наружная 640', 'Перегородка ГКЛ 100', 'Внутренняя 250']),
    'Колонны': ('Колонна_ЖБ', ['400 × 400', '500 × 500']),
    'Перекрытия': ('Перекрытие', ['ЖБ 220', 'ЖБ 200']),
}
rnd = random.Random(46_48)


def element(i):
    cat = rnd.choice(list(CATS))
    fam, types = CATS[cat]
    return {'uid': f'uid-{i:06d}', 'cat': cat, 'family': fam, 'type': rnd.choice(types),
            'params': {'ADSK_Марка': f'М-{rnd.randint(1, 99)}', 'Уровень': f'Уровень {rnd.randint(1, 9)}',
                       'Комментарий': ''},
            'geom': f'{rnd.getrandbits(64):016x}'}


def save(name, version, elements):
    OUT.mkdir(exist_ok=True)
    (OUT / name).write_text(json.dumps({'model': 'AR_K2', 'version': version, 'elements': elements},
                                       ensure_ascii=False), encoding='utf-8')


v46 = [element(i) for i in range(N)]
v48 = [json.loads(json.dumps(e)) for e in v46]
expected = {}
# удаления
for e in rnd.sample(v48, DEL):
    v48.remove(e)
    expected[e['uid']] = {'kind': 'Removed', 'attrs': []}
# изменения
for e in rnd.sample(v48, MOD):
    attrs = set()
    for what in rnd.sample(['type', 'family', 'geom', 'param', 'param_new'], rnd.randint(1, 3)):
        if what == 'type':
            e['type'] = e['type'] + ' (изм.)'; attrs.add('Тип')
        elif what == 'family':
            e['family'] = e['family'] + '_ПВХ'; attrs.add('Семейство')
        elif what == 'geom':
            e['geom'] = f'{rnd.getrandbits(64):016x}'; attrs.add('Геометрия')
        elif what == 'param':
            e['params']['ADSK_Марка'] = e['params']['ADSK_Марка'] + 'а'; attrs.add('Параметр:ADSK_Марка')
        else:
            e['params']['Предел огнестойкости'] = 'EI 30'; attrs.add('Параметр:Предел огнестойкости')
    expected[e['uid']] = {'kind': 'Modified', 'attrs': sorted(attrs)}
# добавления
for i in range(ADD):
    e = element(N + i)
    v48.append(e)
    expected[e['uid']] = {'kind': 'Added', 'attrs': []}
rnd.shuffle(v48)  # порядок элементов не должен влиять на результат

save('AR_K2_v46.json', 46, v46)
save('AR_K2_v48.json', 48, v48)
(OUT / 'expected.json').write_text(json.dumps(expected, ensure_ascii=False, sort_keys=True, indent=0), encoding='utf-8')
kinds = [v['kind'] for v in expected.values()]
print(f'ТЕСТ-01: v46={len(v46)}, v48={len(v48)}, добавлено={kinds.count("Added")}, '
      f'удалено={kinds.count("Removed")}, изменено={kinds.count("Modified")}')
