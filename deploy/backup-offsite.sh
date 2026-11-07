#!/usr/bin/env bash
# Копия базы ВНЕ сервера (D49, решение владельца 06.11.2026 — Hetzner Storage Box; шаг e выходных 07.11.2026).
# Запускается после deploy/backup.sh (таймер deploy/systemd/gesetzportal-backup.timer): берёт самую свежую копию из
# BACKUP_DIR и отправляет её restic'ом — копии шифруются ДО отправки, ключ (пароль) — только у владельца.
# Хранится: 7 ежедневных + 4 еженедельных (≈ 21 ГБ). Ничего не покупает и не регистрирует.
#
# Настройка (один раз, на сервере; места [..] заполняет владелец):
#   apt install restic
#   /etc/gesetzportal/restic.env  (chmod 600):
#     RESTIC_REPOSITORY=sftp:[uXXXXXX]@[uXXXXXX].your-storagebox.de:gesetzportal
#     RESTIC_PASSWORD_FILE=/etc/gesetzportal/restic.pass    # пароль шифрования — копию хранить у владельца отдельно!
#   restic init  (с теми же переменными; SSH-ключ сервера добавлен в Storage Box)
# Проверка: deploy/backup-offsite.sh --check  (restic check + список снимков)
set -euo pipefail
DIR="${BACKUP_DIR:-/var/backups/gesetzportal}"
ENV_FILE="${RESTIC_ENV:-/etc/gesetzportal/restic.env}"
# RESTIC можно переопределить (репетиция без установки: restic в Docker, локальный репозиторий)
RESTIC="${RESTIC:-restic}"
if [ -f "$ENV_FILE" ]; then set -a; . "$ENV_FILE"; set +a; fi
: "${RESTIC_REPOSITORY:?RESTIC_REPOSITORY не задан ($ENV_FILE)}"

if [ "${1:-}" = "--check" ]; then
  $RESTIC check
  $RESTIC snapshots --tag gesetzportal
  exit 0
fi

LATEST=$(ls -1t "$DIR"/gesetzportal-*.dump 2>/dev/null | head -1 || true)
[ -n "$LATEST" ] || { echo "Нет копии в $DIR — сначала deploy/backup.sh"; exit 1; }
# Копия старше суток — значит, backup.sh не сработал: отправлять старую молча нельзя
if [ -z "$(find "$LATEST" -mmin -1500)" ]; then echo "Свежей копии нет (последняя: $LATEST) — проверить backup.sh"; exit 1; fi

$RESTIC backup --tag gesetzportal --host gesetzportal "$LATEST"
$RESTIC forget --tag gesetzportal --keep-daily 7 --keep-weekly 4 --prune
echo "Отправлено вне сервера: $LATEST"
