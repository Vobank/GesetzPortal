// Подготовка к тесту «Leben in Deutschland» (E7): прогресс и таймер пробного экзамена — только в этом браузере
// (localStorage / sessionStorage), на сервер ничего не уходит. Без JavaScript страницы работают: ответы и итог считает
// сервер, не видно только прогресса и часов.
(() => {
    const KEY = 'gp-learn-v1';

    function load() {
        try { return JSON.parse(localStorage.getItem(KEY) || '{}') || {}; } catch { return {}; }
    }

    function save(data) {
        try { localStorage.setItem(KEY, JSON.stringify(data)); } catch { /* приватный режим — без прогресса */ }
    }

    // Результат ответа: data-learn-record="I-001" data-learn-correct="1" (страница вопроса, итог экзамена)
    function record() {
        const data = load();
        let changed = false;
        document.querySelectorAll('[data-learn-record]').forEach(el => {
            const id = el.getAttribute('data-learn-record');
            if (!id) return;
            data[id] = el.getAttribute('data-learn-correct') === '1' ? 1 : 0;
            changed = true;
        });
        if (changed) save(data);
        return data;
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
            try { localStorage.removeItem(KEY); } catch { /* нечего удалять */ }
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
        show(record());
        reset();
        timer();
        cards();
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
    else init();
})();
