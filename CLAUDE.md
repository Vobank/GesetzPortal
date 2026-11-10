# GesetzPortal

Рабочее название. Профессиональный сайт о федеральном законодательстве Германии с тремя режимами:
**чтение законов**, **консультация** (ответ на вопрос со ссылками на конкретные нормы)
и **обучение**. Аудитория — весь мир, первая волна — 12 языков.

Документы проекта: `docs/roadmap.md` (шаги и текущий статус), `docs/hosting-2026-11.md` (сравнение хостинга), `docs/decisions.md`
(решения, причины, отвергнутые варианты, открытые вопросы), `docs/known-issues.md`
(ограничения и долги; если файла нет — создать при первой найденной проблеме).

## Как мы работаем

- **Claude Code сам пишет код, собирает, запускает тесты и коммитит каждый законченный шаг.**
  Владелец ставит задачи, проверяет результат и принимает решения по открытым вопросам.
- Шаг = законченный кусок работы + отдельный коммит с сообщением на русском
  (пример: «Импортёр законов»). Исправления — отдельными коммитами.
- **Резервная копия:** приватный репозиторий https://github.com/Vobank/GesetzPortal (ветка `main`).
  После каждого коммита — `git push`. `git push --force` — только с согласия владельца.
- Перед коммитом: `dotnet build` без ошибок **и без предупреждений**, все тесты зелёные.
  Если что-то не удалось проверить — прямо сказать владельцу, не выдавать за проверенное.
- **В конце каждого шага обязательно обновить `docs/roadmap.md` (статус, хеш коммита, текущий шаг)
  и `docs/decisions.md` (новые решения с причинами и отвергнутыми вариантами).**
  Новые ограничения — в `docs/known-issues.md`. Документы коммитятся вместе с шагом.
- **Общение с владельцем — на русском, объяснения простые.** Владелец не профессиональный
  разработчик: без лишнего жаргона, с точными командами, если ему нужно что-то сделать самому.
- Открытый вопрос из `docs/decisions.md` не решать молча: предложить вариант с причинами
  и дождаться ответа владельца.
- **Замечания владельца к текстам ИИ** — `docs/editorial/remarks.json` (страница `/ru/redaktion`, D46): в начале работы
  смотреть открытые (`done: false`), исправлять текст по базе и ставить `done: true`. Отметку «проверено» ставит только
  владелец (кнопка на странице или команда `editorial-review` по его указанию).
- **Скачивание с чужих сайтов — постоянное правило:** перед любым автоматическим скачиванием с нового сайта (или нового
  адреса на известном) сначала проверить robots.txt и условия использования. Если запрещено или неясно — не скачивать
  даже пробно (ни одного запроса к данным), а спросить владельца. Брать только то, что сайт официально выкладывает для
  скачивания, с паузой между запросами, как у импорта законов (300 мс).
- Перед необратимыми действиями (удаление данных, `git push --force`, массовый переразбор
  в продакшене) — спросить владельца.
- **Ничего платного без согласия владельца — постоянное правило.** Прежде чем делать что-то,
  что стоит денег (ключи API и запросы к платным моделям, хостинг, домен, платные сервисы
  и подписки), остановиться и сообщить владельцу: что это, зачем, сколько примерно стоит
  и есть ли бесплатная альтернатива. Продолжать только после его ответа.

## Главные требования владельца

- **Не похоже на продукт ИИ**: ориентир — юридические издания (beck-online), не чат-боты.
  Без пузырей чата, градиентов, «искр».
- **Консультация не отходит от темы**: только право Германии, только по найденным в базе нормам,
  каждая ссылка в ответе проверяется кодом. Нет основания — честно сказать, не выдумывать.
- Качество важнее скорости («можем писать хоть месяц»).
- Позиционирование — правовая **информация**, не Rechtsberatung (RDG).
- Продукт для всех: чтение и поиск — бесплатно и без регистрации; консультации — за пакеты (D10, варианты — Q4).
- Цель по качеству — уровень профессионального юриста в Германии (D11); позиционирование при этом не меняется,
  совместимость с RDG и реклама — вопрос к юристу (Q8, первоочередной).
- Репозиторий приватный; перед возможным открытием кода — проверка истории на секреты и лицензия (P7).

## Стек

- .NET 10, C#, Visual Studio Community 2026; решение `GesetzPortal.slnx` в `C:\Projects\GesetzPortal`.
- ASP.NET Core + Blazor (серверный рендеринг ради SEO, интерактивность — Interactive Server).
- PostgreSQL 17 + pgvector в Docker (`docker-compose.yml`, образ `pgvector/pgvector:pg17`).
- EF Core + Npgsql.EntityFrameworkCore.PostgreSQL + Pgvector.EntityFrameworkCore (версии — в `.csproj`).
- xUnit. Языковая модель, модель эмбеддингов и хостинг — **открытые вопросы**.

## Структура решения

```
src/GesetzPortal.Web             сайт (Blazor, static SSR). Есть: чтение законов (Pages/LawListPage — поиск по названию, фильтры, W10, QuestionPage — консультация, C11,
                                 Learn*Page — подготовка к Einbürgerungstest, E7, Learning:Enabled,
                                 LawPage, ProvisionPage), поиск (SearchPage), локализация (Localization/,
                                 Resources/*.resx — 12 языков, 9 из них «не проверено», L1).
                                 План: поиск, консультация, обучение, юр. страницы
src/GesetzPortal.Core            доменная модель без внешних зависимостей
  Laws/                          Law, StructureNode, Norm, NormVersion, Subsection, CrossReference, Citation
  Glossary/                      LegalTerm, LegalTermTranslation, LegalTermAlias, LegalTermNorm (словарь синонимов)
  Localization/                  SupportedLanguages (12 языков)
src/GesetzPortal.Infrastructure  БД и внешние источники
  Persistence/                   GesetzPortalDbContext, Configurations/, Migrations/
  Search/                        LawSearch (гибридный поиск; SearchScope: все законы — HNSW, S3a, «вес» законов S11 / ядро консультации, S10), LawImportance (вес закона по ссылкам), Synonyms (словарь синонимов, S7), IQueryRewriter (S8), EmbeddingIndexer, OllamaEmbeddingClient
  Areas/                         law-areas.json (отрасли всех законов, W11), LawAreaRules, LawAreaSync
  Packages/                      packages.json (цены и ВСЕ тексты пакетов, D54), CreditLedger (журнал консультаций), LoginLinks, тестовый банк
  Glossary/                      synonyms.json (словарь синонимов), glossary.json (глоссарий, G1), GlossarySync, TermGlossarySync
  Gii/                           разбор XML gesetze-im-internet.de, разбор ссылок, справочник законов
  Import/                        LawImporter (запись в БД, редакции), ReferenceResolver
  Reading/                       LawReader (данные для страниц; список законов с фильтрами — W10), LawDirectory (поиск по названию, алфавит), ReferenceLinker (ссылки в HTML)
src/GesetzPortal.Ai              консультация: ConsultationService, модели Ollama/Anthropic (C1), CitationChecker;
                                 Search/QueryRewriter — переписывание вопроса перед поиском (S8)
tools/GesetzPortal.Eval          проба консультации: prepare / run / import-claude / score (C3, C4), rewrite-eval (S8), classify-areas (W11)
src/GesetzPortal.Importer        фоновый сервис импорта (ImportWorker, ImportOptions)
tests/GesetzPortal.Tests         Core/, Gii/ (синтетический GiiSample.cs и настоящие фрагменты Gii/Real/*.xml), Reading/
```
Ссылки: Infrastructure→Core; Ai→Core,Infrastructure; Importer→Core,Infrastructure,Ai (перевод заголовков, T1);
Web→Core,Infrastructure,Ai; Tests→Core,Infrastructure,Ai,Web.

## Команды (PowerShell, из корня репозитория)

```powershell
docker compose up -d                                   # база (gesetzportal-db, 5432), Ollama (gesetzportal-ollama, 11434; на этой машине — на видеокарте через .env, S5) и Mailpit (письма сайта — http://localhost:8025, D73; просмотр шаблонов — /dev/briefe)
docker exec gesetzportal-ollama ollama pull bge-m3      # модель для поиска по смыслу (один раз, ~1,2 ГБ)
dotnet build GesetzPortal.slnx
dotnet test GesetzPortal.slnx
$env:GESETZPORTAL_SEARCH_EVAL="1"; dotnet test GesetzPortal.slnx --filter Category=SearchQuality   # 30 + 10 вопросов, нужны база и Ollama ($env:GESETZPORTAL_SEARCH_SCOPE="core" — как консультация, только ядро; $env:GESETZPORTAL_IMPORTANCE="0" — без «веса» законов; GESETZPORTAL_MAIN_BLOCK, GESETZPORTAL_SEARCH_LIMIT — вариант S12)
$env:GESETZPORTAL_E2E="1"; dotnet test GesetzPortal.slnx --filter Category=E2E   # проверки в Chrome на ширине телефона, в т. ч. обход 20 страниц 360/390, светлая/тёмная (D47; GESETZPORTAL_AXE_JS — axe) (сайт поднимается в тесте; нужны база и Ollama)
powershell -ExecutionPolicy Bypass -File .\db-migrate.ps1 -Name <ИмяМиграции>   # создать и применить
powershell -ExecutionPolicy Bypass -File .\db-migrate.ps1                       # только применить
dotnet run --project src\GesetzPortal.Importer                                  # импорт ядра (22 закона)
dotnet run --project src\GesetzPortal.Importer -- --Import:ForceReparse=true    # переразобрать всё
dotnet run --project src\GesetzPortal.Importer -- --Import:GlossaryOnly=true --Import:ExitAfterRun=true   # только словарь синонимов, глоссарий и отрасли (law-areas.json) в базу
dotnet run --project src\GesetzPortal.Importer -- --Import:ExportTranslations=data\title-translations.jsonl.gz --Import:ExitAfterRun=true   # резервная копия платных переводов (D41; RestoreTranslations — вернуть недостающие; ReplaceTranslations — заменить все одной транзакцией, D49)
dotnet run --project src\GesetzPortal.Importer -- --Import:EurLex=32024L1346,32024R1347,32024R1348,32024R1349,32024R1350,32024R1351,32024R1356,32024R1358 --Import:EurLexReport=report.md --Embeddings:AllLaws=true --Import:ExitAfterRun=true   # акты ЕС в актуальной редакции (D45a, D45b); затем dotnet run --project tools\GesetzPortal.Eval -- eurlex-check data\eu-acts.json report.md --update
dotnet run --project src\GesetzPortal.Importer -- --Import:FiguresOnly=true --Import:ExitAfterRun=true   # сверка сумм и ставок в текстах с законами (D69; реестр Editorial/figures.json)
dotnet run --project src\GesetzPortal.Web                                       # сайт: http://localhost:5161
git config core.hooksPath .githooks                                             # один раз в новом клоне: проверка документов перед коммитом (D38)
```
Документы `docs/*.md` и CLAUDE.md проверяет `tools/check-docs.sh` (перед коммитом и в GitHub Actions): не удалены, не пусты,
не короче 70 %. Осознанное сокращение — `$env:GESETZPORTAL_ALLOW_DOC_SHRINK="1"` перед `git commit`. Скрипты правки
документов: сначала собрать весь новый текст, потом открывать файл на запись.
Миграции: проект Infrastructure, стартовый Web, папка `Persistence/Migrations` (делает `db-migrate.ps1`). На сервере SDK нет —
миграции SQL-скриптом `dotnet ef migrations script --idempotent` (D48); SQL в миграциях — с «;» в конце (тест `MigrationSqlTests`).
Строка подключения `ConnectionStrings:Default` — в `appsettings.Development.json` проектов Web
и Importer, только для разработки. Режимы импорта `Import:Mode`: `Core`, `All` (~6500 законов), `List`. В `Import:Laws` и `LawCatalog` —
папки gesetze-im-internet.de (`Law.SourceSlug`: "aufenthg_2004"), на сайте — короткие адреса (`Law.Slug`: "aufenthg").

## Договорённости по коду

- **Скрипты `.ps1` сохранять в UTF-8 с BOM** — без BOM Windows PowerShell 5.1 ломает кириллицу.
- Идентификаторы — на английском; комментарии и XML-doc — на русском; немецкие юридические
  термины — в оригинале (Absatz, Gliederung, Rechtsberatung).
- Core не зависит от PostgreSQL/Npgsql/Pgvector: tsvector — shadow-свойство,
  эмбеддинги — отдельная сущность в Infrastructure.
- Каждая сущность настраивается своим `IEntityTypeConfiguration` в `Persistence/Configurations`.
- Перечисления хранятся строками. Номера норм и абзацев — строки («535a», «1a»).
- `DateTimeOffset` — в UTC; «сегодня» для редакций — дата по Europe/Berlin.
- Тексты законов всегда на немецком; переводятся интерфейс и ответы.
  Ссылки на нормы формирует только `Citation` («§ 535 Abs. 1 BGB»).
- HTML норм — только белый список тегов с экранированием (`ContentRenderer`).
- Новая логика разбора — сначала тест, по возможности на реальном фрагменте закона.
- После изменения парсера или разбора ссылок — прогон с `ForceReparse=true` и сверка цифр.

## Текущий шаг

**Шаг 6 (консультация): проба сделана бесплатно 01.11.2026, ждёт решения владельца по Q1 (модель для
сайта) и Q3 (хостинг).** Сделано: шаги 3c, 4, 4a (замечания), 5 (поиск, 25 из 30), код консультации с
выбором модели и проба gemma4:12b / Claude Opus 5.5 / Claude Sonnet 5.5 — `docs/eval/` (оценки программы и
Claude Code — раздельно, C4); нормы до 12 000 знаков (C6), переспрос при чужом языке (C5) — повтор пробы
`docs/eval/consultation-2026-11-01-v2/`; локальные gemma4:12b и gpt-oss:20b не подходят (C7),
Qwen 27b отложена до своего сервера. Словарь синонимов сделан (S7, все записи «не проверено»). 15 вопросов владельца прогнаны как есть
(`docs/eval/owner-questions-2026-11-01/`); по ним сделаны правки: переписывание вопроса перед поиском (S8,
настройка `QueryRewrite`), словарь, инструкции, законы AsylbLG/OWiG/StVO/BKatV и BefBedV (ядро — 22 закона). Контрольные 5
вопросов владельца прогнаны (`docs/eval/owner-control-2026-11-01/`): ответ по существу в 4 из 4. Ждём решения
владельца по Q3 и модели переписывания; Q1 — предварительно Opus (C9). **Шаг 7:** интерфейс на 12 языках сделан
(L1, переводы «не проверено»), видимые языки — настройкой (L2); пилот глоссария — 30 терминов (G1), расширение — после
просмотра владельцем. Сравнение хостинга — `docs/hosting-2026-11.md` и под замер нагрузки `docs/hosting-comparison-2026-11.md` (04.11.2026; Q3 отложен), варианты монетизации — `docs/monetization-2026-11.md`
(Q4; отложен до юриста, рабочий вариант B). Ночью 01.11.2026 в локальную базу загружены все 6 143 закона и векторы для
всех (`docs/night-2026-11-01.md`). 02.11.2026: индекс векторов (S3a, поиск 0,04–0,07 с), консультация ищет только
по ядру (S10) — `docs/eval/search-all-laws-2026-11-02/`. Навигация по законам и отрасли — предложение
`docs/law-navigation-2026-11.md` (Q17, Q18) — решения владельца 02.11.2026: поиск («вес» законов, S11), навигация (W10) и отрасли всех законов (W11, 30 законов — владельцу на проверку) сделаны;
ссылки на нормы вне ядра при отказе консультации и счётчик отказов — сделано (Q19, C10); ссылки по полному названию (R10);
поиск на сайте — главные законы блоком без «веса» (S12, Q20). Страница консультации `/{язык}/frage` сделана (C11, gemma
локально, на запущенном сайте выключена). **Дизайн по `docs/design-brief.md`:** пункты 1–3 сделаны (основа стиля, шапка,
главная `/{язык}`, снимки `docs/design/2026-11-02-home/`), цвет — петроль; пункт 4 — частями со снимками и остановкой: 4.1 (результаты поиска) принята, поправки владельца сделаны (D14, порог
«подходящих норм» S13); 4.2 (чтение, D15) и 4.3 (/frage, D16) сделаны 03.11.2026 — ждут ответа владельца (отчёт
`docs/reports/2026-11-03-day.md`); 4.4 — глоссарий (D19) и страницы тем (D21, только локально, `Topics:Enabled`=false
на сервере) сделаны 03.11.2026 днём — отчёт `docs/reports/2026-11-03-afternoon.md`, ждут ответа владельца. Перевод заголовков
(T1, T1a): сделан 03.11.2026 через API — заголовки и названия всех законов, для ядра с учётом закона и раздела, разделы
оглавления; всего ≈ $2,53; ежедневно — новые (предел $1). Отчёт вечера — `docs/reports/2026-11-03-evening.md`; план
обновления сайта — `docs/deploy-plan-2026-11.md` (не выполнять без «да» владельца). На сервере переписывание поиска выключено (S14).
**Этапы запуска (D29):** 1) бесплатный справочник, 2) автоматические ответы — после заключения юриста по RDG и DSGVO,
3) платные пакеты — после письменного заключения по RDG; **консультацию не включать до заключения юриста.** Поиск — формой
и по короткой ссылке, вопрос не в адресе (D24). Отчёт ночи 03.11.2026 — `docs/reports/2026-11-03-night.md`.
Ночь 04.11.2026 — `docs/reports/2026-11-04-night.md`: безопасность (D30), сервер в Docker и /health (`deploy/`, D31), скорость
(шрифты GP Sans/GP Serif, сжатие, D32), поисковики — выключено настройкой `Seo:IndexingEnabled` (D33), качество данных (D34). Папка для юриста — `docs/legal/`.
День 04.11.2026 — `docs/reports/2026-11-04-day.md`: ключ API только из `GESETZPORTAL_ANTHROPIC_API_KEY` (D35), обновление
законов раз в неделю (D36), тема вопроса над результатами поиска (D37), глоссарий 300 терминов de+ru (G2). Обучение (E1):
первая аудитория — приехавшие, первый продукт — подготовка к Einbürgerungstest; план `docs/learning-einbuergerungstest-plan-2026-11.md`
(E2, Q23) — **не делать до ответа владельца**; затем словарь писем ведомств; кейсы — после юриста. Вечер 04.11.2026:
ответы теста — по актуальному каталогу BAMF, тексты не менять, источник указывать (E2); отличия базы от PDF BAMF —
`docs/eval/einbuergerungstest-katalog-2026-11-04/`; PDF BAMF и картинки — юристу (раздел C); поиск 8 из 18 принят;
проверка документов (D38). Поздний вечер 04.11.2026: глоссарий исправлен по проверке владельца (18 правок); **шаг 8 начат**
(E3–E6): каталог 460 вопросов `Infrastructure/Learning/einbuergerungstest.json` (версия BAMF, где расходится; описания
картинок BAMF вместо картинок), ответы (2 «не уверен» — владельцу, `antworten-pruefen.md`), пилот 30 объяснений —
ждёт замечаний владельца; PDF BAMF проверяется раз в месяц (`.github/workflows/bamf-katalog.yml`). Вечер 04.11.2026 —
`docs/reports/2026-11-04-evening.md`: шаг 8.5 (страницы теста, E7), рабочий режим в Docker (D39), сервер 4 vCPU / 8 ГБ (D40),
план словаря писем (E8), вводные формулы (D34a).
День 05.11.2026 — `docs/reports/2026-11-05-day.md`, сводка — `docs/status-2026-11-05.md`: резервная копия платных переводов
(D41), пометка ИИ и реестр проверок редакцией (D42), настройка источника каталога `Learning:CatalogSource` (D43), Impressum
и вопросы юристу (D44), 37 писем и страницы `/{язык}/briefe` (E13, `Letters:Enabled`=false на сервере), карточки терминов,
проверки Playwright (`Category=E2E`, E14).
Ночь 06.11.2026 — `docs/reports/night-2026-11-06.md`: одно письмо в BfJ о решениях судов (Q25), пакет для адвоката
`docs/legal/anwalt-anfrage/`, контрольный набор поиска (S15), проверка телефона Playwright (D47), репетиция обновления
сервера — миграции SQL-скриптом (D48).
06.11.2026, день и вечер: письма владельца (BfJ, адвокату) и PDF для адвоката; разбор промахов поиска (S16) и правки —
паспорта норм без заголовков (S16a), порядок внутри закона (S16b), третий набор вопросов, подтягивание словарём не включено
(S16c); замена переводов одной транзакцией, модель и база прогреваются при запуске (D49, D49a); копии — Storage Box.
Запущенный сайт не обновлять до конца пункта 4.
**Аккаунты (D73, 10.11.2026)** — сделаны у себя: регистрация с подтверждением адреса, вход по паролю, passkeys,
двухфакторный вход по желанию, смена пароля и e-mail («Это был не я»), «Мои данные» (DSGVO); вход по ссылке убран; письма —
Mailpit; на сервере выключено вместе с пакетами. Итог — `docs/reports/accounts-2026-11-10.md`; юристу — E22, E23.
**Первоочередной открытый вопрос — Q8 (юрист).** К дальнейшему расширению глоссария (другие языки) и шагу 8 не переходить без
указания владельца. Платный API — только с согласия (правило выше). Подробно — `docs/roadmap.md`.
