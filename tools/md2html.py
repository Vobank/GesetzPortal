"""Мини-перевод Markdown -> HTML для краткого описания (заголовки, абзацы, списки с вложенностью, **жирный**, `код`)."""
import html, re, sys

src, dst = sys.argv[1], sys.argv[2]
lines = open(src, encoding='utf-8').read().split('\n')

def inline(t):
    t = html.escape(t, quote=False)
    t = re.sub(r'\*\*(.+?)\*\*', r'<strong>\1</strong>', t)
    t = re.sub(r'`(.+?)`', r'<code>\1</code>', t)
    return t

out, para, stack = [], [], []  # stack: уровни открытых <ul>
item = None  # (level, text)

def flush_item():
    global item
    if item is not None:
        out.append('<li>' + inline(item[1]) + '</li>')
        item = None

def flush_para():
    global para
    if para:
        out.append('<p>' + inline(' '.join(para)) + '</p>')
        para = []

def close_lists(to=0):
    flush_item()
    while len(stack) > to:
        out.append('</ul>'); stack.pop()

for raw in lines:
    line = raw.rstrip()
    m = re.match(r'^(\s*)- (.*)$', line)
    if line.startswith('#'):
        flush_para(); close_lists()
        level = len(line) - len(line.lstrip('#'))
        out.append(f'<h{level}>{inline(line[level:].strip())}</h{level}>')
    elif m:
        flush_para(); flush_item()
        level = len(m.group(1)) // 2 + 1
        while len(stack) < level: out.append('<ul>'); stack.append(level)
        while len(stack) > level: out.append('</ul>'); stack.pop()
        item = (level, m.group(2))
    elif line == '':
        flush_para()
        if item is None and stack: pass
    elif item is not None and raw.startswith(' '):
        item = (item[0], item[1] + ' ' + line.strip())
    else:
        close_lists(); para.append(line.strip())
flush_para(); close_lists()

css = """
@page { size: A4; margin: 16mm 17mm 15mm 17mm; }
body { font-family: Arial, Helvetica, sans-serif; font-size: 9.6pt; line-height: 1.38; color: #111; }
h1 { font-size: 13.5pt; margin: 0 0 6pt; }
h2 { font-size: 11pt; margin: 11pt 0 3pt; color: #0b4f55; }
p { margin: 0 0 5pt; }
ul { margin: 0 0 5pt; padding-left: 15pt; }
ul ul { margin: 2pt 0 0; }
li { margin: 0 0 2.5pt; }
code { font-family: Consolas, 'Courier New', monospace; font-size: 8.8pt; }
"""
doc = f'<!DOCTYPE html><html lang="de"><head><meta charset="utf-8"><title>GesetzPortal – Kurzbeschreibung</title><style>{css}</style></head><body>' + '\n'.join(out) + '</body></html>'
open(dst, 'w', encoding='utf-8').write(doc)
print('ok', len(out))
