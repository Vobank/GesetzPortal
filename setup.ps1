# ============================================================
#  GesetzPortal — создание решения и всех проектов
#  Запуск (из папки, где лежат setup.ps1 и docker-compose.yml):
#    powershell -ExecutionPolicy Bypass -File .\setup.ps1
# ============================================================

$ErrorActionPreference = 'Stop'

function Run([string]$cmd) {
    Write-Host "> $cmd" -ForegroundColor DarkGray
    Invoke-Expression $cmd
    if ($LASTEXITCODE -ne 0) { throw "Команда завершилась с ошибкой: $cmd" }
}

# --- Проверка .NET SDK --------------------------------------
$sdk = (dotnet --version)
Write-Host ".NET SDK: $sdk" -ForegroundColor Cyan
if (-not $sdk.StartsWith('10.')) {
    throw "Нужен .NET SDK 10. Установите его через Visual Studio Installer (Modify) или с dot.net."
}

# --- Решение ------------------------------------------------
Run "dotnet new sln -n GesetzPortal"
Run "dotnet new gitignore"

# --- Проекты ------------------------------------------------
# Сайт: Blazor с серверным рендерингом (хорошо для поисковиков)
Run "dotnet new blazor -n GesetzPortal.Web -o src/GesetzPortal.Web -f net10.0 --interactivity Server --empty"

# Модели предметной области (без зависимостей)
Run "dotnet new classlib -n GesetzPortal.Core -o src/GesetzPortal.Core -f net10.0"

# База данных, EF Core, pgvector
Run "dotnet new classlib -n GesetzPortal.Infrastructure -o src/GesetzPortal.Infrastructure -f net10.0"

# Поиск, фильтр темы, проверка ссылок, ответы ИИ
Run "dotnet new classlib -n GesetzPortal.Ai -o src/GesetzPortal.Ai -f net10.0"

# Фоновый сервис импорта законов
Run "dotnet new worker -n GesetzPortal.Importer -o src/GesetzPortal.Importer -f net10.0"

# Тесты
Run "dotnet new xunit -n GesetzPortal.Tests -o tests/GesetzPortal.Tests -f net10.0"

# Удаляем пустые файлы-заглушки из шаблонов
Remove-Item src/GesetzPortal.Core/Class1.cs, src/GesetzPortal.Infrastructure/Class1.cs, src/GesetzPortal.Ai/Class1.cs -ErrorAction SilentlyContinue

# --- Добавляем проекты в решение ----------------------------
$sln = (Get-ChildItem -Filter "GesetzPortal.sln*" | Select-Object -First 1).Name
Run "dotnet sln $sln add src/GesetzPortal.Web src/GesetzPortal.Core src/GesetzPortal.Infrastructure src/GesetzPortal.Ai src/GesetzPortal.Importer tests/GesetzPortal.Tests"

# --- Ссылки между проектами ---------------------------------
Run "dotnet add src/GesetzPortal.Infrastructure reference src/GesetzPortal.Core"
Run "dotnet add src/GesetzPortal.Ai reference src/GesetzPortal.Core src/GesetzPortal.Infrastructure"
Run "dotnet add src/GesetzPortal.Importer reference src/GesetzPortal.Core src/GesetzPortal.Infrastructure"
Run "dotnet add src/GesetzPortal.Web reference src/GesetzPortal.Core src/GesetzPortal.Infrastructure src/GesetzPortal.Ai"
Run "dotnet add tests/GesetzPortal.Tests reference src/GesetzPortal.Core src/GesetzPortal.Infrastructure src/GesetzPortal.Ai"

# --- NuGet-пакеты -------------------------------------------
Run "dotnet add src/GesetzPortal.Infrastructure package Npgsql.EntityFrameworkCore.PostgreSQL"
Run "dotnet add src/GesetzPortal.Infrastructure package Pgvector.EntityFrameworkCore"
Run "dotnet add src/GesetzPortal.Web package Microsoft.EntityFrameworkCore.Design"
Run "dotnet add src/GesetzPortal.Importer package Microsoft.EntityFrameworkCore.Design"

# Инструмент для миграций базы данных
dotnet tool install --global dotnet-ef 2>$null
if ($LASTEXITCODE -ne 0) { dotnet tool update --global dotnet-ef | Out-Null }

# --- Проверочная сборка -------------------------------------
Run "dotnet build $sln"

# --- Git ----------------------------------------------------
if (Get-Command git -ErrorAction SilentlyContinue) {
    Run "git init"
    Run "git add ."
    Run "git commit -m `"Начальная структура решения GesetzPortal`""
}

Write-Host ""
Write-Host "Готово! Откройте $sln в Visual Studio." -ForegroundColor Green
