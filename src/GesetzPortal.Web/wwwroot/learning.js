// Подготовка к тесту «Leben in Deutschland» (E7): прогресс и таймер пробного экзамена — только в этом браузере
// (localStorage / sessionStorage), на сервер ничего не уходит. Без JavaScript страницы работают: ответы и итог считает
// сервер, не видно только прогресса и часов.
(() => {
    const KEY = 'gp-learn-v1';
    // История для «Моего пути подготовки» (Q28, вариант А): ответы и пробные экзамены с датой — тоже только здесь
    const LOG_KEY = 'gp-learn-log-v1';
    const LOG_MAX = 1000;

    function loadLog() {
        try { const log = JSON.parse(localStorage.getItem(LOG_KEY) || '[]'); return Array.isArray(log) ? log : []; } catch { return []; }
    }

    function saveLog(log) {
        try { localStorage.setItem(LOG_KEY, JSON.stringify(log.slice(-LOG_MAX))); } catch { /* приватный режим — без истории */ }
    }

    function load() {
        try { return JSON.parse(localStorage.getItem(KEY) || '{}') || {}; } catch { return {}; }
    }

    function save(data) {
        try { localStorage.setItem(KEY, JSON.stringify(data)); } catch { /* приватный режим — без прогресса */ }
    }

    // Результат ответа: data-learn-record="I-001" data-learn-correct="1" (страница вопроса, итог экзамена)
    function record() {
        const data = load();
        const log = loadLog();
        const now = Date.now();
        // Перезагрузка той же страницы не записывает ответ второй раз
        const recent = (match) => log.some(e => now - e.t < 10 * 60000 && match(e));
        let changed = false;
        document.querySelectorAll('[data-learn-record]').forEach(el => {
            const id = el.getAttribute('data-learn-record');
            if (!id) return;
            const ok = el.getAttribute('data-learn-correct') === '1' ? 1 : 0;
            data[id] = ok;
            if (!recent(e => e.id === id && e.ok === ok)) log.push({ t: now, id, ok });
            changed = true;
        });
        // Итог пробного экзамена: data-learn-exam="29" data-learn-total="33" data-learn-passed="1"
        const exam = document.querySelector('[data-learn-exam]');
        if (exam) {
            const r = Number(exam.getAttribute('data-learn-exam')), n = Number(exam.getAttribute('data-learn-total'));
            const passed = exam.getAttribute('data-learn-passed') === '1' ? 1 : 0;
            if (!recent(e => e.exam && e.r === r && e.n === n)) log.push({ t: now, exam: 1, r, n, p: passed });
        }
        if (changed) save(data);
        saveLog(log);
        return data;
    }

    // «Мой путь подготовки»: история (экзамены и вопросы по дням) и ошибки — вопросы, где последний ответ неверный
    function path(data) {
        const root = document.querySelector('[data-learn-path]');
        if (!root) return;
        const log = loadLog();
        const list = root.querySelector('[data-learn-history]');
        const day = t => new Date(t).toLocaleDateString(document.documentElement.lang || undefined);
        const rows = [];
        log.filter(e => e.exam).forEach(e => rows.push({ t: e.t, text: `${list.dataset.examLabel}: ${e.r} / ${e.n} ${e.p ? '✓' : '✗'}`, cls: e.p ? 'is-correct' : 'is-wrong' }));
        const byDay = new Map();
        log.filter(e => e.id).forEach(e => {
            const key = day(e.t);
            const d = byDay.get(key) || { t: e.t, n: 0, ok: 0 };
            d.n += 1; d.ok += e.ok; d.t = Math.max(d.t, e.t);
            byDay.set(key, d);
        });
        byDay.forEach(d => rows.push({ t: d.t, text: `${list.dataset.practiceLabel}: ${d.n} · ✓ ${d.ok}` }));
        rows.sort((a, b) => b.t - a.t).slice(0, 30).forEach(row => {
            const li = document.createElement('li');
            const date = document.createElement('span');
            date.className = 'learn-history__date';
            date.textContent = day(row.t);
            const what = document.createElement('span');
            what.textContent = row.text;
            if (row.cls) li.classList.add(row.cls);
            li.append(date, what);
            list.append(li);
        });
        if (rows.length) {
            list.hidden = false;
            root.querySelector('[data-learn-history-empty]').hidden = true;
        }
        let mistakes = 0;
        root.querySelectorAll('[data-mistake-id]').forEach(li => {
            const wrong = data[li.getAttribute('data-mistake-id')] === 0;
            li.hidden = !wrong;
            if (wrong) mistakes += 1;
        });
        if (mistakes) {
            root.querySelector('[data-learn-mistakes-empty]').hidden = true;
            root.querySelector('[data-learn-mistakes-count]').textContent = String(mistakes);
        }
    }

    function show(data) {
        // «7 из 26 верно» у тем
        document.querySelectorAll('[data-learn-progress]').forEach(el => {
            const ids = el.getAttribute('data-learn-progress').split(' ').filter(Boolean);
            const right = ids.filter(id => data[id] === 1).length;
            if (!Object.keys(data).length) return;
            el.textContent = ' · ' + el.getAttribute('data-template').replace('{0}', right).replace('{1}', ids.length);
        });
        // Отметки в списке вопросов темы
        document.querySelectorAll('[data-learn-id]').forEach(el => {
            const v = data[el.getAttribute('data-learn-id')];
            el.classList.toggle('is-correct', v === 1);
            el.classList.toggle('is-wrong', v === 0);
        });
        const box = document.querySelector('[data-learn-reset-box]');
        if (box && Object.keys(data).length) box.hidden = false;
    }

    function reset() {
        document.querySelectorAll('[data-learn-reset]').forEach(button => button.addEventListener('click', () => {
            try { localStorage.removeItem(KEY); localStorage.removeItem(LOG_KEY); } catch { /* нечего удалять */ }
            location.reload();
        }));
    }

    // Таймер экзамена: начало хранится на время вкладки (перезагрузка страницы не сбрасывает часы)
    function timer() {
        const box = document.querySelector('[data-exam-timer]');
        const form = document.getElementById('exam-form');
        if (!box || !form) return;
        const minutes = Number(box.getAttribute('data-minutes')) || 60;
        const startKey = 'gp-exam-start:' + box.getAttribute('data-sheet');
        let start = Number(sessionStorage.getItem(startKey));
        if (!start) {
            start = Date.now();
            try { sessionStorage.setItem(startKey, String(start)); } catch { /* без сохранения */ }
        }
        const clock = box.querySelector('[data-exam-clock]');
        box.hidden = false;
        let submitted = false;
        form.addEventListener('submit', () => { submitted = true; });
        const tick = () => {
            const left = Math.max(0, start + minutes * 60000 - Date.now());
            const m = Math.floor(left / 60000), s = Math.floor(left / 1000) % 60;
            clock.textContent = `${m}:${String(s).padStart(2, '0')}`;
            box.classList.toggle('is-ending', left < 5 * 60000);
            if (left === 0 && !submitted) { submitted = true; form.submit(); return; }
            setTimeout(tick, 1000);
        };
        tick();
    }

    // Карточки терминов (пункт 7, 05.11.2026): ящики 1–5, «Знаю» — в следующий ящик, «Ещё не знаю» — в первый.
    // Ящик 1 — повторить сегодня (в конце очереди), 2–5 — через 1, 3, 7, 14 дней. Только в этом браузере.
    const CARDS_KEY = 'gp-cards-v1';
    const DAYS = [0, 0, 1, 3, 7, 14];
    const DAY = 86400000;

    function cards() {
        const list = document.querySelector('[data-cards]');
        if (!list) return;
        let state;
        try { state = JSON.parse(localStorage.getItem(CARDS_KEY) || '{}') || {}; } catch { state = {}; }
        const store = () => { try { localStorage.setItem(CARDS_KEY, JSON.stringify(state)); } catch { /* без прогресса */ } };
        const items = [...list.querySelectorAll('[data-card]')];
        const stats = document.querySelector('[data-cards-stats]');
        const done = document.querySelector('[data-cards-done]');
        const resetBox = document.querySelector('[data-cards-reset-box]');
        const now = Date.now();
        // Очередь: сначала просроченные повторения, потом новые карточки (по порядку глоссария)
        const due = items.filter(li => { const s = state[li.dataset.card]; return s && s.due <= now; })
            .sort((a, b) => state[a.dataset.card].due - state[b.dataset.card].due);
        const fresh = items.filter(li => !state[li.dataset.card]).slice(0, 20);   // новых — не больше 20 за раз
        const queue = [...due, ...fresh];
        list.classList.add('is-deck');

        const learned = () => items.filter(li => (state[li.dataset.card]?.box || 0) >= 5).length;
        const render = () => {
            items.forEach(li => { li.hidden = li !== queue[0]; });
            const current = queue[0];
            if (current) {
                const details = current.querySelector('details');
                details.open = false;
                current.querySelector('[data-card-rate]').hidden = false;
            }
            done.hidden = !!current;
            stats.hidden = false;
            stats.textContent = stats.dataset.template
                .replace('{0}', String(queue.length)).replace('{1}', String(learned())).replace('{2}', String(items.length));
            resetBox.hidden = !Object.keys(state).length;
        };

        list.addEventListener('click', event => {
            const button = event.target.closest('[data-card-answer]');
            if (!button) return;
            const li = queue.shift();
            const knew = button.dataset.cardAnswer === '1';
            const box = knew ? Math.min(Math.max(state[li.dataset.card]?.box || 1, 1) + 1, 5) : 1;   // новая и «знаю» — сразу в ящик 2 (через день)
            state[li.dataset.card] = { box, due: Date.now() + DAYS[box] * DAY };
            if (box === 1) queue.push(li);     // ещё не знаю — вернётся в этот же раз, в конце очереди
            store();
            render();
            const next = queue[0]?.querySelector('summary');
            if (next) next.focus(); else done.focus();
        });

        document.querySelector('[data-cards-reset]')?.addEventListener('click', () => {
            try { localStorage.removeItem(CARDS_KEY); } catch { /* нечего удалять */ }
            location.reload();
        });
        render();
    }

    function init() {
        const data = record();
        show(data);
        path(data);
        reset();
        timer();
        cards();
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
    else init();
})();
