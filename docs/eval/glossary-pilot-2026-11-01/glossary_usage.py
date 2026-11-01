"""Использован ли перевод из глоссария: пары (вопрос, термин из блока <glossary>), где ответ упоминает понятие
(немецкий термин или перевод) хотя бы в одном из двух вариантов; перевод «использован», если в ответе есть
основы всех значимых слов перевода (до скобки)."""
import sys, os, re, json
sys.stdout.reconfigure(encoding="utf-8")
base = sys.argv[1]
model = "claude-claude-opus-5-5"

def words(s):
    return re.findall(r"[\w’'-]+", s.lower())

def stems(translation):
    main = translation.split("(")[0]
    ws = [w for w in words(main) if len(w) >= 4]
    return [w[:max(4, len(w) - 2)] for w in ws]

def has_all(answer, st):
    aw = words(answer)
    return bool(st) and all(any(w.startswith(s) for w in aw) for s in st)

rows = []
for name in sorted(os.listdir(os.path.join(base, "gl-on", "prompts"))):
    qid = name[:-4]
    prompt = open(os.path.join(base, "gl-on", "prompts", name), encoding="utf-8").read()
    m = re.search(r"<glossary>(.*?)</glossary>", prompt, re.S)
    if not m: continue
    terms = re.findall(r"^- (.+?) → (.+)$", m.group(1), re.M)
    ans = {}
    for v in ("gl-off", "gl-on"):
        p = os.path.join(base, v, "answers", model, qid + ".txt")
        ans[v] = open(p, encoding="utf-8").read() if os.path.exists(p) else ""
    for term, tr in terms:
        st = stems(tr)
        mentioned = any(term.lower().split()[0] in a.lower() or has_all(a, st) for a in ans.values())
        if not mentioned: continue
        rows.append((qid, term, tr.split(" (")[0], has_all(ans["gl-off"], st), has_all(ans["gl-on"], st),
                     term.lower() in ans["gl-off"].lower(), term.lower() in ans["gl-on"].lower()))

n = len(rows)
print(f"Пар «вопрос — термин», где понятие упомянуто: {n}")
print(f"Перевод из глоссария в ответе: без глоссария {sum(r[3] for r in rows)}, с глоссарием {sum(r[4] for r in rows)}")
print(f"Немецкий термин в ответе: без глоссария {sum(r[5] for r in rows)}, с глоссарием {sum(r[6] for r in rows)}")
print()
print("| Вопрос | Термин | Перевод глоссария | Без глоссария | С глоссарием |")
print("|---|---|---|---|---|")
for r in rows:
    print(f"| {r[0]} | {r[1]} | {r[2]} | {'да' if r[3] else 'нет'} | {'да' if r[4] else 'нет'} |")
