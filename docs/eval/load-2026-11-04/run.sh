#!/bin/bash
# run.sh <имя> <посетителей> <пауза, с> <длительность>
export MSYS_NO_PATHCONV=1
S='C:/Users/fromo/AppData/Local/Temp/claude/bfa5e4e585ab2492/0cfede9a-ccae-4f64-915a-d7a35c73b653/scratchpad/k6'
name=$1; vus=$2; think=$3; dur=$4
stats="$S/stats-$name.csv"; : > "$stats"
( while true; do docker stats --no-stream --format '{{.Name}},{{.CPUPerc}},{{.MemUsage}}' gesetzportal-prodtest-web-1 gesetzportal-prodtest-db-1 gesetzportal-prodtest-ollama-1 >> "$stats" 2>/dev/null; done ) &
sampler=$!
docker run --rm --network gesetzportal-prodtest_default -v "$S:/data" grafana/k6:0.57.0 run -q \
  -e VUS=$vus -e THINK=$think -e DUR=$dur --summary-export /data/summary-$name.json /data/load.js > "$S/k6-$name.txt" 2>&1
kill $sampler; wait $sampler 2>/dev/null
python -I - "$S" "$name" <<'EOF'
import json, sys, re, collections
S, name = sys.argv[1], sys.argv[2]
d = json.load(open(f'{S}/summary-{name}.json'))
m = d['metrics']
dur = m['http_req_duration']
reqs = m['http_reqs']
fails = m.get('checks', {})
def ms(x): return f"{x:.0f}"
out = {'name': name, 'reqs': reqs['count'], 'rps': round(reqs['rate'], 1),
       'p50': ms(dur['med']), 'p95': ms(dur['p(95)']), 'p99': ms(dur['p(99)']), 'max': ms(dur['max']),
       'checks_ok': round(fails.get('value', 0) * 100, 2)}
for k, v in m.items():
    if k.startswith('http_req_duration{name:'):
        out[k[23:-1] + '_p95'] = ms(v['p(95)']); out[k[23:-1] + '_med'] = ms(v['med'])
cpu = collections.defaultdict(list); mem = collections.defaultdict(list)
def tomb(s):
    n, u = re.match(r'([\d.]+)\s*([KMG]i?B)', s).groups()
    return float(n) * {'KiB': 1/1024, 'MiB': 1, 'GiB': 1024, 'KB': 1/1000, 'MB': 1, 'GB': 1000}[u]
for line in open(f'{S}/stats-{name}.csv'):
    p = line.strip().split(',')
    if len(p) < 3: continue
    c = p[0].replace('gesetzportal-prodtest-', '').replace('-1', '')
    cpu[c].append(float(p[1].rstrip('%'))); mem[c].append(tomb(p[2].split('/')[0].strip()))
for c in cpu:
    out[c + '_cpu_avg%'] = round(sum(cpu[c]) / len(cpu[c]))
    out[c + '_cpu_max%'] = round(max(cpu[c]))
    out[c + '_mem_maxMiB'] = round(max(mem[c]))
print(json.dumps(out, ensure_ascii=False))
open(f'{S}/results.jsonl', 'a').write(json.dumps(out, ensure_ascii=False) + '\n')
EOF
