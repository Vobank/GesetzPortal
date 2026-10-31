# ============================================================
#  Обновление схемы базы данных
#
#  Создать новую миграцию и применить её:
#    powershell -ExecutionPolicy Bypass -File .\db-migrate.ps1 -Name InitialCreate
#
#  Только применить уже созданные миграции:
#    powershell -ExecutionPolicy Bypass -File .\db-migrate.ps1
# ============================================================

param([string]$Name)

$ErrorActionPreference = 'Stop'
$common = @(
    '--project', 'src/GesetzPortal.Infrastructure',
    '--startup-project', 'src/GesetzPortal.Web'
)

if ($Name) {
    Write-Host "Создаю миграцию '$Name'..." -ForegroundColor Cyan
    dotnet ef migrations add $Name @common --output-dir Persistence/Migrations
    if ($LASTEXITCODE -ne 0) { throw "Не удалось создать миграцию." }
}

Write-Host "Применяю миграции к базе..." -ForegroundColor Cyan
dotnet ef database update @common
if ($LASTEXITCODE -ne 0) { throw "Не удалось обновить базу. Запущен ли Docker с базой?" }

Write-Host "База данных обновлена." -ForegroundColor Green
