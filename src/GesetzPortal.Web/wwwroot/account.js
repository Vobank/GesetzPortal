// Поле пароля (аккаунты, D73): кнопка «Показать / Скрыть». Без скрипта кнопка скрыта, поле работает как обычно.
document.querySelectorAll('[data-password-toggle]').forEach(function (button) {
    var field = document.getElementById(button.getAttribute('data-password-toggle'));
    if (!field) return;
    button.hidden = false;
    button.addEventListener('click', function () {
        var show = field.type === 'password';
        field.type = show ? 'text' : 'password';
        button.textContent = button.getAttribute(show ? 'data-hide' : 'data-show');
        button.setAttribute('aria-pressed', show ? 'true' : 'false');
        field.focus();
    });
});
