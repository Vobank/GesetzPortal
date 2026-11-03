"""Проба перевода заголовков норм (оценка для владельца, 03.11.2026): gemma4:12b (Ollama) и Claude по подписке (claude -p)."""
import json, subprocess, sys, time, urllib.request, os, io

HERE = os.path.dirname(os.path.abspath(__file__))
rows = [l.rstrip('\n').split('\t') for l in io.open(os.path.join(HERE, 'titles.tsv'), encoding='utf-8') if l.strip()]
SYSTEM = ("You translate headings of sections of German federal statutes into Russian for a legal information website "
          "for laypeople and lawyers. Translate precisely, using established Russian terminology for German law; keep German "
          "legal concepts recognisable (do not localise them to Russian law). No explanations, no German in the output. "
          "Input: numbered lines 'N. law abbreviation | section | heading'. Output exactly one line per input: 'N. translation'.")
user = '\n'.join(f'{i+1}. {r[0]} | {r[1]} | {r[2]}' for i, r in enumerate(rows))

def parse(text):
    out = {}
    for line in text.splitlines():
        line = line.strip()
        if '.' in line[:4] and line.split('.', 1)[0].isdigit():
            n, t = line.split('.', 1)
            out[int(n)] = t.strip()
    return out

def gemma():
    body = json.dumps({'model': 'gemma4:12b', 'stream': False, 'think': False, 'options': {'temperature': 0},
                       'messages': [{'role': 'system', 'content': SYSTEM}, {'role': 'user', 'content': user}]}).encode()
    t = time.time()
    r = json.load(urllib.request.urlopen(urllib.request.Request('http://localhost:11434/api/chat', body, {'Content-Type': 'application/json'}), timeout=600))
    return r['message']['content'], time.time() - t, r.get('prompt_eval_count'), r.get('eval_count')

def claude(model):
    empty = os.path.join(HERE, 'empty'); os.makedirs(empty, exist_ok=True)
    t = time.time()
    p = subprocess.run(['claude', '-p', '--model', model, '--output-format', 'json', '--system-prompt', SYSTEM, user],
                       cwd=empty, capture_output=True, text=True, encoding='utf-8', timeout=600)
    j = json.loads(p.stdout)
    u = j.get('usage', {})
    return j['result'], time.time() - t, u.get('input_tokens'), u.get('output_tokens')

which = sys.argv[1]
text, secs, tin, tout = gemma() if which == 'gemma' else claude(which)
res = parse(text)
io.open(os.path.join(HERE, which + '.json'), 'w', encoding='utf-8').write(json.dumps(
    {'model': which, 'seconds': round(secs, 1), 'input_tokens': tin, 'output_tokens': tout,
     'translations': [res.get(i + 1) for i in range(len(rows))], 'raw': text}, ensure_ascii=False, indent=1))
print(which, round(secs, 1), 's', tin, tout, 'parsed', len(res), 'of', len(rows))
