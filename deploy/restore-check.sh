#!/usr/bin/env bash
# Проверка восстановления (D31): копия восстанавливается ТОЛЬКО во временную базу gesetzportal_restore_check, числа строк
# сравниваются с рабочей базой, временная база удаляется. Рабочая база не меняется.
#   deploy/restore-check.sh /var/backups/gesetzportal/gesetzportal-2026-11-04-0400.dump
set -euo pipefail
FILE="${1:?Укажите файл копии}"
TMP=gesetzportal_restore_check
# COMPOSE можно переопределить (репетиция на компьютере владельца: + docker-compose.localtest.yml, D48)
COMPOSE="${COMPOSE:-docker compose -f deploy/docker-compose.prod.yml --env-file deploy/production.env}"
PSQL="$COMPOSE exec -T db psql -U gesetzportal -v ON_ERROR_STOP=1"
$PSQL -d postgres -c "DROP DATABASE IF EXISTS $TMP" -c "CREATE DATABASE $TMP"
$COMPOSE exec -T db pg_restore -U gesetzportal -d "$TMP" --no-owner < "$FILE"
COUNTS="SELECT (SELECT count(*) FROM \"Laws\") || ' ' || (SELECT count(*) FROM \"Norms\") || ' ' || (SELECT count(*) FROM \"Subsections\") || ' ' || (SELECT count(*) FROM \"SubsectionEmbeddings\") || ' ' || (SELECT count(*) FROM \"TitleTranslations\") || ' ' || (SELECT count(*) FROM \"TranslatedNormTitles\")"
WORK=$($PSQL -d gesetzportal -t -A -c "$COUNTS")
REST=$($PSQL -d "$TMP" -t -A -c "$COUNTS")
$PSQL -d postgres -c "DROP DATABASE $TMP"
echo "Рабочая (законы, нормы, абзацы, векторы, переводы, паспорта): $WORK"
echo "Из копии:                                                   $REST"
[ "$WORK" = "$REST" ] && echo "Восстановление проверено: числа совпадают" || { echo "РАЗЛИЧИЕ — проверить копию"; exit 1; }
