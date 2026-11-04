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

    function init() {
        show(record());
        reset();
        timer();
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
    else init();
})();
