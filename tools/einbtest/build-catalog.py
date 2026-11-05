"""Сборка каталога вопросов Einbürgerungstest (E2) — разовый инструмент, результат проверяется и коммитится.

  python tools/einbtest/build-catalog.py <anlage.txt> <bamf.txt> <bamf-alts.json> <bamf.pdf> <выход.json>

anlage.txt     — текст Anlage 1 EinbTestV из базы (абзацы по порядку, как отдаёт psql -At)
bamf.txt       — `pdftotext -enc UTF-8 gesamtfragenkatalog-lebenindeutschland.pdf` (без -layout)
bamf-alts.json — описания картинок из PDF BAMF (tools/einbtest/bamf-alts.py, нужен pypdf)

Правило владельца (05.11.2026, E12): основа — текст Anlage 1; из PDF BAMF — только варианты ответа там, где изменились
факты (FACT_UPDATES), с пометкой «по каталогу BAMF». Тексты не менять. Картинки до ответа юриста не показываются — вместо них свои короткие описания (E15).
Правильные ответы, темы и объяснения в этом файле не создаются: при пересборке они переносятся из прежнего выхода.
"""
import hashlib, io, json, re, sys, unicodedata
sys.stdout.reconfigure(encoding="utf-8")

ANLAGE, BAMF, ALTS, PDF, OUT = sys.argv[1:6]
STATES = [('BW', 'Baden-Württemberg'), ('BY', 'Bayern'), ('BE', 'Berlin'), ('BB', 'Brandenburg'), ('HB', 'Bremen'),
          ('HH', 'Hamburg'), ('HE', 'Hessen'), ('MV', 'Mecklenburg-Vorpommern'), ('NI', 'Niedersachsen'),
          ('NW', 'Nordrhein-Westfalen'), ('RP', 'Rheinland-Pfalz'), ('SL', 'Saarland'), ('SN', 'Sachsen'),
          ('ST', 'Sachsen-Anhalt'), ('SH', 'Schleswig-Holstein'), ('TH', 'Thüringen')]
NAMES = [n for _, n in STATES]
# Вопросы, где в каталоге BAMF изменились факты (новый канцлер, новые крупнейшие фракции) — варианты ответа берутся из PDF
FACT_UPDATES = {'I-072', 'I-073'}


def clean(s):
    return re.sub(r'\s+', ' ', unicodedata.normalize('NFC', s)).strip()


def norm(s):
    """Сравнение без различий в кавычках, многоточиях, пробелах у «/» и подписях «Bild N»."""
    s = s.replace('„', '"').replace('“', '"').replace('”', '"').replace(',,', '"').replace('…', '...')
    s = s.replace('–', '-').replace('—', '-').replace('’', "'")
    s = re.sub(r'\s*/\s*', '/', s)
    s = re.sub(r'^Bild (\d)$', r'\1', s)
    return re.sub(r'\s+', ' ', s).strip()


# ---------- PDF BAMF: вопросы и страницы ----------
pages = io.open(BAMF, encoding='utf-8').read().split('\x0c')
bamf = {}          # (state, n) -> dict
state = ''
for page_no, page in enumerate(pages, 1):
    text = re.sub(r'Seite \d+ von 191', ' ', page)
    text = re.sub(r'(?m)^Bild \d\s*$', ' ', text)
    for m in re.finditer(r'Teil (I|II) (?:Allgemeine Fragen|Fragen für das Bundesland ([^\n]+))\n|Aufgabe (\d+)\s', text):
        if m.group(1):
            state = clean(m.group(2)) if m.group(1) == 'II' else ''
            continue
        n = int(m.group(3))
        bamf[(state, n)] = {'page': page_no, 'start': m.end(), 'text': text}
# тело каждой задачи — до следующей задачи (может переходить на следующую страницу)
keys = list(bamf)
flat = []
for k in keys:
    flat.append(k)
for i, k in enumerate(flat):
    b = bamf[k]
    body = b['text'][b['start']:]
    nxt = re.search(r'Aufgabe \d+\s|Teil II ', body)
    if nxt:
        body = body[:nxt.start()]
    elif i + 1 < len(flat):
        # продолжение на следующих страницах до следующей задачи
        nb = bamf[flat[i + 1]]
        for p in range(b['page'] + 1, nb['page'] + 1):
            t = re.sub(r'Seite \d+ von 191', ' ', pages[p - 1])
            t = re.sub(r'(?m)^Bild \d\s*$', ' ', t)
            cut = re.search(r'Aufgabe \d+\s|Teil II ', t)
            body += ' ' + (t[:cut.start()] if cut else t)
    pieces = re.split(r'[□]', body)
    q = re.sub(r'^\d+\.\s+', '', clean(pieces[0]))
    credit = None
    cm = re.search(r'\s*((?:©|In Anlehnung an ).*)$', q)     # подпись к картинке, не текст вопроса
    if cm:
        credit, q = clean(cm.group(1)), q[:cm.start()].strip()
    b.update(question=q, options=[clean(p) for p in pieces[1:]], credit=credit)

# ---------- Anlage 1 ----------
anl = {}
renumbered = []
state, cur = '', None
for line in io.open(ANLAGE, encoding='utf-8').read().split('\n'):
    s = line.strip()
    if s.startswith('Fragen für') and any(n in s for n in NAMES):
        state = next(n for n in sorted(NAMES, key=len, reverse=True) if n in s)
        cur = None
        continue
    m = re.match(r'^(\d+)\.\s+(.*)$', s)
    if m and not s.startswith(('⃞', '☐')):
        n = int(m.group(1))
        if (state, n) in anl:                       # Brandenburg: «2.» дважды
            renumbered.append(f'{state} {n}→{n + 1}')
            n += 1
        cur = {'question': m.group(2), 'options': [], 'picture': False}
        anl[(state, n)] = cur
        continue
    if cur is None:
        continue
    if '[Abbildung]' in s or '①' in s:
        cur['picture'] = True
    if s.startswith(('⃞', '☐')):
        cur['options'].append(s[1:].strip())
    elif not s or '[Abbildung]' in s:
        continue
    elif cur['options']:
        cur['options'][-1] += ' ' + s
    else:
        cur['question'] += ' ' + s


def strip_pic(x):
    x = re.sub(r'[①②③④|]|\[Abbildung\]', ' ', x)
    x = re.sub(r'\s*Teil II\s*$', '', x)
    return clean(x)


for v in anl.values():
    v['question'] = strip_pic(v['question'])
    if v['picture']:
        v['question'] = re.sub(r'(\s+\d)+$', '', v['question'])
    v['options'] = [strip_pic(o) for o in v['options']]

assert set(anl) == set(bamf), (sorted(set(anl) ^ set(bamf)))[:10]
assert all(len(v['options']) == 4 for v in list(anl.values()) + list(bamf.values()))

# ---------- описания картинок по страницам ----------
alts = json.load(io.open(ALTS, encoding='utf-8'))
by_page = {}
for a in alts:
    if a['alt'].startswith('Logo '):
        continue
    by_page.setdefault(a['page'], []).append(a['alt'].strip())

# ---------- прежний выход: ответы, темы, объяснения ----------
previous, previous_meta = {}, {}
try:
    old_catalog = json.load(io.open(OUT, encoding='utf-8-sig'))
    previous_meta = old_catalog.get('meta', {})
    for q in old_catalog['questions']:
        previous[q['id']] = q
except FileNotFoundError:
    pass

code = dict((n, c) for c, n in STATES)
questions, used_pages = [], set()
for key in sorted(bamf, key=lambda k: (NAMES.index(k[0]) + 1 if k[0] else 0, k[1])):
    st, n = key
    a, b = anl[key], bamf[key]
    qid = f'I-{n:03d}' if not st else f'{code[st]}-{n:02d}'
    # Решение владельца 05.11.2026 (E12, вместо E2): основа — текст Anlage 1 EinbTestV (§ 5 Abs. 1 UrhG); из PDF BAMF —
    # только варианты ответа, где изменились факты (FACT_UPDATES); косметические отличия BAMF не переносятся
    # (каталог BAMF может охраняться как база данных, §§ 87a–87c UrhG).
    if qid in FACT_UPDATES:
        src = {'question': a['question'], 'options': b['options']}
    else:
        src = a
    same = qid not in FACT_UPDATES
    picture = a['picture'] or any(re.fullmatch(r'Bild \d', o) for o in b['options']) or b['credit'] is not None
    images = None
    if picture:
        figs = by_page.get(b['page'], [])
        assert b['page'] not in used_pages, (qid, b['page'])
        used_pages.add(b['page'])
        if len(figs) == 4:
            images = [{'label': f'Bild {i + 1}', 'description': d} for i, d in enumerate(figs)]
        elif len(figs) == 1:
            images = [{'label': None, 'description': figs[0]}]
        else:
            raise SystemExit(f'{qid}: на странице {b["page"]} картинок {len(figs)}')
    q = {
        'id': qid, 'state': st or None, 'number': n,
        'question': src['question'],
        'options': [f'Bild {o}' if picture and re.fullmatch(r'\d', o) else o for o in src['options']],
        'source': 'anlage' if same else 'bamf',
        'images': images, 'imageCredit': b['credit'],
    }
    # Вариант 2 настройки источника (D43, Learning:CatalogSource=Bamf): версия PDF BAMF там, где она отличается от
    # Anlage (как до E12); на сайте показывается только при этой настройке.
    differs = not (norm(a['question']) == norm(b['question']) and [norm(x) for x in a['options']] == [norm(x) for x in b['options']])
    if differs and (b['question'], b['options']) != (q['question'], src['options']):
        q['bamf'] = {'question': b['question'],
                     'options': [f'Bild {o}' if picture and re.fullmatch(r'\d', o) else o for o in b['options']]}
    old = previous.get(qid, {})
    # Описания картинок — свои, короткие, по фактам (решение владельца 05.11.2026, E15), не тексты BAMF: переносятся из
    # прежнего каталога; описание BAMF остаётся только у новой картинки — его нужно заменить своим
    if images and old.get('images') and [i['label'] for i in old['images']] == [i['label'] for i in images]:
        q['images'] = old['images']
    elif images:
        print(f'{qid}: описание картинки из PDF BAMF — заменить своим (E15)')
    for field in ('answer', 'answerCertain', 'topic', 'norms', 'explanation'):
        if field in old:
            q[field] = old[field]
    questions.append(q)

assert len(questions) == 460 and len(used_pages) == len(by_page), (len(questions), sorted(set(by_page) - used_pages))
meta = {
    'bamfUrl': 'https://www.bamf.de/SharedDocs/Anlagen/DE/Integration/Einbuergerung/gesamtfragenkatalog-lebenindeutschland.pdf',
    'bamfStand': '07.05.2025',
    'bamfSha256': hashlib.sha256(open(PDF, 'rb').read()).hexdigest(),
    'anlage': 'Anlage 1 EinbTestV (gesetze-im-internet.de, einbtestv), zuletzt geändert durch die 2. ÄndVO vom 21.06.2024',
    'renumbered': renumbered,
}
if 'ownerChecked' in previous_meta:          # проверки владельца на oet.bamf.de переносятся
    meta['ownerChecked'] = previous_meta['ownerChecked']
# Отпечатки вопросов BAMF (E12) после пересборки считаются заново:
#   dotnet run --project tools/GesetzPortal.Eval -- einbtest-fingerprints <bamf.txt> <отпечатки.json> → meta.bamfFingerprints
io.open(OUT, 'w', encoding='utf-8', newline='\n').write(
    json.dumps({'meta': meta, 'questions': questions}, ensure_ascii=False, indent=1) + '\n')
print('вопросов', len(questions), 'из BAMF', sum(q['source'] == 'bamf' for q in questions), 'версия BAMF (D43)', sum('bamf' in q for q in questions),
      'с картинками', sum(q['images'] is not None for q in questions), 'перенумеровано', renumbered)
