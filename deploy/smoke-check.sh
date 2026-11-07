#!/usr/bin/env bash
# Проверка сайта после запуска или обновления (шаг e выходных 07.11.2026). Ничего не меняет — только читает страницы.
#   deploy/smoke-check.sh https://example.de            # сервер
#   deploy/smoke-check.sh http://localhost:5161 local    # репетиция на компьютере владельца (без проверки журналов)
# Проверяет: страницы бесплатной части открываются; выключенные функции (консультация, темы, обучение, письма,
# редакция) — «не найдено»; заголовки безопасности; вопрос поиска не попадает в адрес и в журналы сервера.
# Юридические страницы: LEGAL_PAGES=on — должны открываться (запуск), иначе — «не найдено» (пока черновики).
set -uo pipefail
BASE="${1:?Укажите адрес сайта, например https://example.de}"
MODE="${2:-server}"
LEGAL="${LEGAL_PAGES:-off}"
FAIL=0
ok()  { echo "  ок      $*"; }
bad() { echo "  ОШИБКА  $*"; FAIL=1; }

status() { curl -s -o /dev/null -w "%{http_code}" --max-time 30 "$BASE$1"; }
expect() { local code; code=$(status "$1"); [ "$code" = "$2" ] && ok "$1 → $code" || bad "$1 → $code (нужно $2)"; }

echo "1. Страницы бесплатной части"
for path in /health /de /ru /de/gesetze /ru/gesetze /de/gesetze/bgb /ru/gesetze/bgb/573 /de/gesetze/stgb/123 /ru/glossar /ru/suche; do
  expect "$path" 200
done

echo "2. Выключенные функции — «не найдено» (консультация, темы, обучение, письма, редакция)"
for path in /ru/frage /ru/themen/wohnen /ru/lernen/einbuergerungstest /ru/briefe /ru/redaktion; do
  expect "$path" 404
done
if [ "$LEGAL" = "on" ]; then
  echo "3. Юридические страницы — включены"
  expect /de/impressum 200; expect /de/datenschutz 200
  curl -s --max-time 30 "$BASE/de/impressum" | grep -q '\[Name\]' && bad "в Impressum остались места [Name] — данные не заполнены" || ok "Impressum заполнен"
else
  echo "3. Юридические страницы — пока выключены (LEGAL_PAGES=on — когда включите)"
  expect /de/impressum 404
fi

echo "4. Заголовки безопасности"
HEADERS=$(curl -s -D - -o /dev/null --max-time 30 "$BASE/de")
for h in "Referrer-Policy: strict-origin" "Content-Security-Policy:" "X-Content-Type-Options: nosniff"; do
  echo "$HEADERS" | grep -qi "^$h" && ok "$h" || bad "нет заголовка $h"
done
echo "$HEADERS" | grep -qi "^X-Robots-Tag: noindex" && ok "поисковики пока не индексируют (D33)" || echo "  внимание  X-Robots-Tag noindex нет — индексация включена (Seo:IndexingEnabled)"

echo "5. Поиск: вопрос не в адресе"
MARK="smokecheck$(date +%s)"
LOCATION=$(curl -s -o /dev/null -w "%{redirect_url}" --max-time 30 -X POST --data-urlencode "q=Kündigung $MARK" "$BASE/de/suchen")
case "$LOCATION" in
  *"$MARK"*) bad "вопрос попал в адрес: $LOCATION" ;;
  */de/suche/*) ok "короткая ссылка: ${LOCATION##*/de/suche/}"; expect "${LOCATION#$BASE}" 200 ;;
  *) bad "форма поиска не перенаправила на результаты (ответ: ${LOCATION:-пусто}); если сайт требует токен формы — проверить вручную" ;;
esac

if [ "$MODE" = "server" ]; then
  echo "6. Метка вопроса в журналах сервера (journald за 10 минут, журналы Docker)"
  if command -v journalctl >/dev/null; then
    sleep 2
    journalctl --since "-10min" --no-pager 2>/dev/null | grep -q "$MARK" && bad "метка $MARK найдена в journald" || ok "в journald метки нет"
  else
    echo "  внимание  journalctl нет — проверить журналы вручную: grep $MARK"
  fi
fi

echo
[ "$FAIL" = 0 ] && echo "Проверка пройдена." || echo "Есть ошибки — см. выше."
exit $FAIL
