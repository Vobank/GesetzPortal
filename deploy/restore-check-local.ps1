# Проверка резервной копии на этом компьютере (D31): копия рабочей базы (только чтение, pg_dump) -> восстановление ТОЛЬКО
# во временную базу gesetzportal_restore_check -> сравнение чисел строк -> временная база удаляется. Рабочая база не меняется.
# Запуск из корня репозитория: powershell -ExecutionPolicy Bypass -File deploy/restore-check-local.ps1
$ErrorActionPreference = 'Stop'
$tmp = 'gesetzportal_restore_check'
$dump = '/tmp/gesetzportal-check.dump'
# Кавычки имён таблиц экранированы: Windows PowerShell 5.1 иначе теряет их при передаче в docker
$counts = 'SELECT (SELECT count(*) FROM \"Laws\") || '' '' || (SELECT count(*) FROM \"Norms\") || '' '' || (SELECT count(*) FROM \"Subsections\") || '' '' || (SELECT count(*) FROM \"SubsectionEmbeddings\") || '' '' || (SELECT count(*) FROM \"TitleTranslations\") || '' '' || (SELECT count(*) FROM \"TranslatedNormTitles\")'
$sw = [Diagnostics.Stopwatch]::StartNew()
docker exec gesetzportal-db pg_dump -U gesetzportal -d gesetzportal -Fc -f $dump
$size = docker exec gesetzportal-db du -h $dump
"Копия: $size ($([int]$sw.Elapsed.TotalMinutes) мин)"
docker exec gesetzportal-db psql -U gesetzportal -d postgres -v ON_ERROR_STOP=1 -c "DROP DATABASE IF EXISTS $tmp" -c "CREATE DATABASE $tmp" | Out-Null
docker exec gesetzportal-db pg_restore -U gesetzportal -d $tmp --no-owner $dump
"Восстановлено ($([int]$sw.Elapsed.TotalMinutes) мин)"
$work = docker exec gesetzportal-db psql -U gesetzportal -d gesetzportal -t -A -c $counts
$rest = docker exec gesetzportal-db psql -U gesetzportal -d $tmp -t -A -c $counts
docker exec gesetzportal-db psql -U gesetzportal -d postgres -c "DROP DATABASE $tmp" | Out-Null
docker exec gesetzportal-db rm -f $dump
"Рабочая (законы, нормы, абзацы, векторы, переводы, паспорта): $work"
"Из копии:                                                   $rest"
if ($work -and $work -eq $rest) { "Восстановление проверено: числа совпадают" } else { "РАЗЛИЧИЕ — проверить копию"; exit 1 }
