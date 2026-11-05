#!/usr/bin/env bash
# Резервная копия базы на сервере (D31): pg_dump в сжатом формате, хранить KEEP_DAYS дней (по умолчанию 7).
# Запуск раз в сутки (cron/systemd timer) из корня репозитория:  deploy/backup.sh
set -euo pipefail
DIR="${BACKUP_DIR:-/var/backups/gesetzportal}"
KEEP="${KEEP_DAYS:-7}"
# COMPOSE можно переопределить (репетиция на компьютере владельца: + docker-compose.localtest.yml, D48)
COMPOSE="${COMPOSE:-docker compose -f deploy/docker-compose.prod.yml --env-file deploy/production.env}"
mkdir -p "$DIR"
FILE="$DIR/gesetzportal-$(date +%F-%H%M).dump"
$COMPOSE exec -T db pg_dump -U gesetzportal -d gesetzportal -Fc > "$FILE.tmp"
mv "$FILE.tmp" "$FILE"
find "$DIR" -name 'gesetzportal-*.dump' -mtime +"$KEEP" -delete
echo "Копия: $FILE ($(du -h "$FILE" | cut -f1))"
