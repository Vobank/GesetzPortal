// «Где я» при прокрутке (D12, docs/design-brief.md, раздел 3): когда заголовок страницы закона или нормы (data-where)
// ушёл под шапку, у <html> появляется класс gp-where — в шапке видно «BGB › § 573», внизу — кнопка «Наверх».
// Без JavaScript страница работает как есть: цепочка «где я» стоит над заголовком.
(() => {
    let observer = null;

    // «Все законы» на телефоне: строка плашек листается вбок — выбранная плашка (отрасль, вид, буква) должна быть видна
    function showCurrentChips() {
        document.querySelectorAll('.law-list-page [aria-current="page"]').forEach(chip => {
            const row = chip.parentElement;
            if (row.scrollWidth <= row.clientWidth) return;
            row.scrollLeft += chip.getBoundingClientRect().left - row.getBoundingClientRect().left - 32;
        });
    }

    function init() {
        showCurrentChips();
        document.fonts?.ready.then(showCurrentChips);  // ширина плашек меняется, когда загрузились шрифты
        observer?.disconnect();
        observer = null;
        const root = document.documentElement;
        const marker = document.querySelector('[data-where]');
        const header = document.querySelector('.site-header');
        if (!marker || !header || !('IntersectionObserver' in window)) {
            root.classList.remove('gp-where');
            return;
        }
        observer = new IntersectionObserver(([entry]) => {
            root.classList.toggle('gp-where', !entry.isIntersecting && entry.boundingClientRect.top < header.offsetHeight);
        }, { rootMargin: `-${header.offsetHeight}px 0px 0px 0px` });
        observer.observe(marker);
    }

    // «Фильтры» на телефоне (задание 08.11.2026, п. 6): панель на <details> работает и без JavaScript; с ним — закрывается
    // нажатием на затемнение вокруг панели и клавишей Esc
    document.addEventListener('click', e => {
        if (e.target instanceof HTMLDetailsElement && e.target.matches('details.filters[open]')) e.target.open = false;
    });
    document.addEventListener('keydown', e => {
        const open = document.querySelector('details.filters[open]');
        if (e.key === 'Escape' && open) { open.open = false; open.querySelector('summary')?.focus(); }
    });

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
    else init();
    // Переходы по ссылкам Blazor делает без перезагрузки страницы (enhanced navigation)
    window.Blazor?.addEventListener?.('enhancedload', init);
})();
