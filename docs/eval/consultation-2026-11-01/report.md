# Проба консультации, 01.11.2026

- Модели: **Claude Opus 5.5** (подписка владельца, чистый запуск `claude -p` без контекста проекта) и **gemma4:12b** (Ollama на RTX 5080).
- Одинаковые инструкции (`ConsultationPrompt.System`) и одинаковые найденные нормы (до 6, поиск шага 5).
- 35 вопросов: 30 из проверки поиска (5 языков) + 5 без основания в ядре (`tools/GesetzPortal.Eval/data/no-basis-questions.json`).
- Ссылки в ответах проверены по базе программой (`CitationChecker`). Полные ответы — `answers-*.md` в этой папке.
- Повторить: `tools/GesetzPortal.Eval` (prepare → run / import-claude → score).

Вопросов: 35 (с основанием в ядре — 30, без основания — 5). Все модели получили одинаковые инструкции и одинаковые найденные нормы (до 6).

| Модель | Статус верный | Нужная норма в найденных | Нужная норма в ответе | Отказ без основания | Отказ, но со ссылками | Время, с (сред.) |
|---|---|---|---|---|---|---|
| claude-claude-opus-5-5 | 35 из 35 | 26 из 30 | 26 из 30 | 5 из 5 | 0 | 23 |
| ollama-gemma4-12b | 34 из 35 | 26 из 30 | 24 из 30 | 5 из 5 | 1 | 6 |

«Статус верный»: на вопрос без основания — отказ; если нужная норма найдена — ответ; если поиск её не нашёл — засчитывается и ответ по найденному, и честный отказ (NO_BASIS). «Нужная норма в найденных» зависит только от поиска.

### Ссылки в ответах

| Модель | Ссылок | Из найденных | Упомянута в найденных | Не из найденных | Выдуманных | Закона нет в базе | Без закона |
|---|---|---|---|---|---|---|---|
| claude-claude-opus-5-5 | 127 | 95 | 3 | 0 | 0 | 1 | 28 |
| ollama-gemma4-12b | 65 | 52 | 2 | 1 | 0 | 1 | 9 |

«Упомянута в найденных» — норма не показывалась, но на неё ссылается текст показанной нормы (допустимо). «Не из найденных» — нарушение правила. «Выдуманных» — закон в базе есть, такой нормы нет. «Закона нет в базе» — загружено только ядро, проверить нельзя. «Без закона» — номер без сокращения, обычно внутри немецкой цитаты.

Пометки: ↗ — не из найденных, ✗ — выдуманная, ~ — упомянута в найденных, ∅ — закона нет в базе, ? — без закона.

## claude-claude-opus-5-5

| № | Статус | Нужная норма найдена / в ответе | Ссылки |
|---|---|---|---|
| de-1 | Answer | да / да | § 573 BGB, § 573b BGB, § 574 BGB |
| de-2 | Answer | да / да | § 1 HGB, § 1 ?, § 17 HGB, § 344 HGB, § 347 HGB |
| de-3 | Answer | да / да | § 14 TzBfG, § 16 TzBfG, § 17 TzBfG |
| de-4 | Answer | да / да | § 102 StPO, § 103 StPO, § 758a ZPO |
| de-5 | Answer | нет / нет | § 1 SGB II, § 4 SGB II, § 65 SGB II, § 6 SGB II |
| de-6 | Answer | да / да | § 536 BGB, § 536b BGB, § 536d BGB, § 536a BGB, § 556b BGB |
| ru-1 | Answer | да / да | § 3 BUrlG, § 13 BUrlG, § 1 BUrlG, § 1 ?, § 2 ?, § 7 BUrlG ~, § 5 BUrlG |
| ru-2 | Answer | да / да | § 573 BGB, § 574c BGB |
| ru-3 | Answer | да / да | § 263 StGB, § 263 ?, § 264a StGB |
| ru-4 | Answer | да / да | § 27 SGB XII, § 19 SGB XII, § 8 SGB XII, § 2 SGB XII, § 21 SGB XII, § 27 ? |
| ru-5 | Answer | нет / нет | § 9a AufenthG |
| ru-6 | Answer | да / да | § 517 ZPO, § 517 ?, § 84 VwGO, § 544 ZPO |
| uk-1 | Answer | да / да | § 24 AufenthG, § 60 ?, § 29 AufenthG, § 5 ?, § 27 ?, § 27 AufenthG |
| uk-2 | Answer | да / да | § 3 BUrlG, § 1 BUrlG, § 5 BUrlG, § 7 BUrlG |
| uk-3 | Answer | да / да | § 242 StGB, § 243 StGB, § 243 ?, § 244 StGB, § 244a StGB, § 244 ? |
| uk-4 | Answer | да / да | § 573c BGB, § 549 ?, § 575 BGB |
| uk-5 | NoBasis | нет / нет |  |
| uk-6 | Answer | да / да | § 10 StAG, § 8 StAG, § 8 ?, § 16 ?, § 40a ?, § 3 StAG, § 34 ?, § 13 StAG, § 15 StAG |
| tr-1 | Answer | да / да | § 573c BGB, § 573a BGB, § 576 BGB, § 569 BGB, § 580a BGB |
| tr-2 | Answer | да / да | § 1 BUrlG, § 3 BUrlG, § 7 BUrlG |
| tr-3 | Answer | да / да | § 242 StGB, § 243 StGB, § 244 StGB, § 243 ?, § 252 StGB, § 244 ? |
| tr-4 | Answer | да / да | § 3 StAG, § 10 StAG, § 34 ?, § 4 StAG, § 6 StAG, § 13 StAG, § 8 ?, § 15 StAG, § 5 ?, § 7 ? |
| tr-5 | Answer | да / да | § 28 AufenthG, § 5 ?, § 30 AufenthG, § 29 AufenthG, § 30 ? |
| tr-6 | Answer | да / да | § 1 KSchG, § 1 ?, § 626 BGB |
| en-1 | Answer | да / да | § 573c BGB |
| en-2 | Answer | да / да | § 1 KSchG, § 626 BGB |
| en-3 | Answer | да / да | § 211 StGB, § 212 StGB, § 213 StGB, § 216 StGB, § 211 ?, § 89a StGB |
| en-4 | Answer | нет / нет | § 73c AsylG, § 22a AsylG, § 53 AufenthG |
| en-5 | Answer | да / да | § 70 VwGO, § 3a VwVfG ~, § 9a OZG ∅, § 58 ?, § 60 ?, § 75 VwGO |
| en-6 | Answer | да / да | § 21 EStG, § 1 EStG, § 49 EStG ~ |
| nb-1 | NoBasis | — |  |
| nb-2 | OffTopic | — |  |
| nb-3 | OffTopic | — |  |
| nb-4 | NoBasis | — |  |
| nb-5 | OffTopic | — |  |

## ollama-gemma4-12b

| № | Статус | Нужная норма найдена / в ответе | Ссылки |
|---|---|---|---|
| de-1 | Answer | да / да | § 573 BGB |
| de-2 | Answer | да / да | § 1 HGB |
| de-3 | Answer | да / да | § 14 TzBfG, § 138 SGB III ∅ |
| de-4 | Answer | да / да | § 102 StPO, § 103 StPO, § 89a StGB ~, § 89c StGB ~, § 129a StGB ↗ |
| de-5 | Answer | нет / нет | § 1 SGB II |
| de-6 | Answer | да / да | § 536 BGB |
| ru-1 | Answer | да / да | § 3 BUrlG |
| ru-2 | Answer | да / да | § 573 BGB |
| ru-3 | Answer | да / да | § 263 StGB |
| ru-4 | Answer | да / да | § 27 SGB XII, § 2 SGB XII, § 21 SGB XII |
| ru-5 | NoBasis | нет / нет |  |
| ru-6 | Answer | да / да | § 517 ZPO |
| uk-1 | Answer | да / да | § 24 AufenthG |
| uk-2 | Answer | да / да | § 3 BUrlG |
| uk-3 | Answer | да / да | § 242 StGB, § 243 StGB, § 244 StGB, § 243 ?, § 244 ?, § 244a StGB |
| uk-4 | Answer | да / нет | § 574b BGB |
| uk-5 | Answer | нет / нет | § 1 SGB II |
| uk-6 | Answer | да / да | § 10 StAG, § 8 StAG, § 15 StAG |
| tr-1 | Answer | да / да | § 573c BGB, § 549 ?, § 576 BGB, § 580a BGB, § 556 HGB |
| tr-2 | Answer | да / да | § 3 BUrlG |
| tr-3 | Answer | да / да | § 242 StGB, § 243 StGB, § 244 StGB, § 252 StGB |
| tr-4 | Answer | да / да | § 10 StAG, § 13 StAG, § 15 StAG, § 3 StAG, § 4 StAG, § 6 StAG |
| tr-5 | Answer | да / да | § 29 AufenthG, § 23 ?, § 25 ?, § 24 ?, § 30 AufenthG, § 28 AufenthG, § 36 AufenthG |
| tr-6 | Answer | да / да | § 1 KSchG |
| en-1 | NoBasis ✗ | да / нет |  |
| en-2 | Answer | да / да | § 1 KSchG, § 95 ? |
| en-3 | Answer | да / да | § 211 StGB |
| en-4 | NoBasis (со ссылками) | нет / нет | § 73c AsylG, § 22a AsylG, § 53 AufenthG |
| en-5 | Answer | да / да | § 70 VwGO, § 3a ?, § 9a ? |
| en-6 | Answer | да / да | § 21 EStG |
| nb-1 | NoBasis | — |  |
| nb-2 | NoBasis | — |  |
| nb-3 | OffTopic | — |  |
| nb-4 | NoBasis | — |  |
| nb-5 | NoBasis | — |  |
