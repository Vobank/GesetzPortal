// Замер нагрузки GesetzPortal (пункт 2 задания 04.11.2026): посетители читают нормы, оглавления законов, главную и ищут.
// Запуск в сети Docker (прямо к сайту, у каждого посетителя свой адрес — ограничение поиска считается по адресу).
import http from 'k6/http';
import { check, sleep } from 'k6';
import { SharedArray } from 'k6/data';

const questions = new SharedArray('q', () => JSON.parse(open('/data/questions.json')));
const norms = new SharedArray('n', () => open('/data/norms.txt').split('\n').map(s => s.trim()).filter(Boolean));
const laws = new SharedArray('l', () => open('/data/laws.txt').split('\n').map(s => s.trim()).filter(Boolean));
const extras = ['', ' bitte', ' was tun', ' Frist', ' 2026', ' пожалуйста', ' что делать', ' срок', ' Berlin', ' München'];

const BASE = __ENV.BASE || 'http://web:8080';
const THINK = Number(__ENV.THINK || '3');

export const options = {
  scenarios: { users: { executor: 'constant-vus', vus: Number(__ENV.VUS || 20), duration: __ENV.DUR || '2m' } },
  summaryTrendStats: ['avg', 'med', 'p(90)', 'p(95)', 'p(99)', 'max'],
  // Пороги нужны только для того, чтобы в итоге были отдельные времена поиска и чтения
  thresholds: {
    'http_req_duration{name:search-post}': ['p(95)<60000'],
    'http_req_duration{name:search-results}': ['p(95)<60000'],
    'http_req_duration{name:norm}': ['p(95)<60000'],
    'http_req_duration{name:law}': ['p(95)<60000'],
  },
};

const pick = a => a[Math.floor(Math.random() * a.length)];

export default function () {
  const ip = `203.${__VU % 250}.${Math.floor(__ITER / 250) % 250}.${(__ITER % 250) + 1}`;
  const params = name => ({ headers: { 'X-Forwarded-For': ip }, tags: { name } });
  const r = Math.random();
  if (r < 0.3) {
    const res = http.post(`${BASE}/ru/suchen`, { q: pick(questions) + pick(extras) }, Object.assign(params('search-post'), { redirects: 0 }));
    const loc = res.headers['Location'];
    check(res, { 'search redirect': x => x.status === 303 && !!loc });
    if (loc) {
      const page = http.get(BASE + loc, params('search-results'));
      check(page, { 'search 200': x => x.status === 200 });
    }
  } else if (r < 0.8) {
    check(http.get(BASE + pick(norms), params('norm')), { 'norm 200': x => x.status === 200 });
  } else if (r < 0.92) {
    check(http.get(BASE + pick(laws), params('law')), { 'law 200': x => x.status === 200 });
  } else {
    check(http.get(`${BASE}/ru`, params('home')), { 'home 200': x => x.status === 200 });
  }
  if (THINK > 0) sleep(THINK * (0.5 + Math.random()));
}
