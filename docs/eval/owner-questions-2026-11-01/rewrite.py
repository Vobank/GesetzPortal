import json, sys, urllib.request, time
src, dst, model = sys.argv[1], sys.argv[2], sys.argv[3]
SYSTEM = ("You turn a layperson's question about German law (any language, may contain typos) into a short German search query "
          "for a database of German federal statutes. Correct typos, identify what the person actually asks, and write 5-15 German "
          "legal terms as they appear in statute texts (e.g. 'Kündigung Eigenbedarf Vermieter Familienangehörige'). "
          "Do not name paragraph numbers. Output only the query, one line.")
qs = json.load(open(src, encoding="utf-8"))
for q in qs:
    body = {"model": model, "stream": False, "think": False, "options": {"temperature": 0},
            "messages": [{"role": "system", "content": SYSTEM}, {"role": "user", "content": q["question"]}]}
    t = time.time()
    r = None
    for attempt in range(4):
        try:
            r = json.load(urllib.request.urlopen(urllib.request.Request("http://127.0.0.1:11434/api/chat",
                data=json.dumps(body).encode(), headers={"Content-Type": "application/json"}), timeout=600))
            break
        except Exception as e:
            print("retry", e, flush=True); body["options"]["temperature"] = 0.4; time.sleep(2)
    rw = r["message"]["content"].strip().splitlines()[0]
    print(f'{q["id"]} ({time.time()-t:.1f}s): {rw}', flush=True)
    q["original"] = q["question"]; q["question"] = rw
json.dump(qs, open(dst, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
