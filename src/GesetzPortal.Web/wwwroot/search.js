// Поля поиска (главная, шапка на телефоне, страница поиска; замечание владельца 09.11.2026): Enter — отправить,
// Shift+Enter — новая строка. Только поля с data-enter-submits: платные действия («Получить ответ», платное уточнение)
// отправляются только кнопкой — в их полях Enter, как обычно, переносит строку. Без этого скрипта форма работает кнопкой.
document.addEventListener('keydown', function (e) {
    var field = e.target;
    if (e.key !== 'Enter' || e.shiftKey || e.isComposing || e.keyCode === 229) return;
    if (!(field instanceof HTMLTextAreaElement) || !field.hasAttribute('data-enter-submits') || !field.form) return;
    e.preventDefault();
    // requestSubmit проверяет обязательное поле (пустой вопрос не уходит) и вызывает обычную отправку формы
    if (field.form.requestSubmit) field.form.requestSubmit(); else field.form.submit();
});
