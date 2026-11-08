# Проба консультации — 08.11.2026

Вопросов: 40 (с основанием в ядре — 35, без основания — 5). Все модели получили одинаковые инструкции и одинаковые найденные нормы (до 6).

| Модель | Статус верный | Нужная норма в найденных | Нужная норма в ответе | Отказ без основания | Отказ, но со ссылками | Переспрошено (язык) | Ответ не на языке вопроса | Время, с (сред.) |
|---|---|---|---|---|---|---|---|---|
| ollama-gemma4-12b | 39 из 40 | 35 из 35 | 34 из 35 | 5 из 5 | 0 | 11 (tr-5: ru, en-5: ru, uk-3: ru, en-1: ru, en-2: ru, en-3: de, en-4: de, en-6: ru, nb-1: ru, nb-3: ru, nb-4: ru) | 1 (nb-4) | 5 |
| ollama-gemma4-12b-check | 38 из 40 | 35 из 35 | 33 из 35 | 5 из 5 | 2 | 9 (tr-5: ru, en-5: ru, en-1: ru, en-2: ru, en-3: de, en-6: ru, nb-1: ru, nb-3: ru, nb-4: ru) | 1 (nb-4) | 5 |

«Статус верный»: на вопрос без основания — отказ; если нужная норма найдена — ответ; если поиск её не нашёл — засчитывается и ответ по найденному, и честный отказ (NO_BASIS). «Нужная норма в найденных» зависит только от поиска.

### Ссылки в ответах

| Модель | Ссылок | Из найденных | Упомянута в найденных | Не из найденных | Выдуманных | Закона нет в базе | Без закона |
|---|---|---|---|---|---|---|---|
| ollama-gemma4-12b | 88 | 72 | 4 | 1 | 0 | 0 | 11 |
| ollama-gemma4-12b-check | 90 | 75 | 4 | 0 | 0 | 0 | 11 |

«Упомянута в найденных» — норма не показывалась, но на неё ссылается текст показанной нормы (допустимо). «Не из найденных» — нарушение правила. «Выдуманных» — закон в базе есть, такой нормы нет. «Закона нет в базе» — загружено только ядро, проверить нельзя. «Без закона» — номер без сокращения, обычно внутри немецкой цитаты.

Пометки: ↗ — не из найденных, ✗ — выдуманная, ~ — упомянута в найденных, ∅ — закона нет в базе, ? — без закона.

### Промахи поиска и что ответила консультация (проверка программой)

Вопросов, где нужной нормы нет в первых пяти найденных: 5. Модели видят до 6 норм, поэтому норма на 6-м месте им ещё доступна.

| № | Язык | Вопрос | Нужная норма | Место в найденных | ollama-gemma4-12b | ollama-gemma4-12b-check |
|---|---|---|---|---|---|---|
| de-5 | de | Wer erhält Bürgergeld als Grundsicherung für Arbeitsuchende? | sgb-ii/7 | 8-е | ответ, нужная норма в ответе | ответ, нужная норма в ответе |
| ru-4 | ru | Кто имеет право на социальную помощь на жизнь? | sgb-xii/19, sgb-xii/27 | 7-е | ответ, нужная норма в ответе | ответ, нужная норма в ответе |
| ru-5 | ru | Какие условия нужны для получения бессрочного разрешения на поселение? | aufenthg/9 | 7-е | ответ, нужная норма в ответе | ответ, нужная норма в ответе |
| uk-5 | uk | Хто має право на базове забезпечення для шукачів роботи? | sgb-ii/7 | 7-е | ответ, нужная норма в ответе | ответ, нужная норма в ответе |
| en-4 | en | Who is recognised as a refugee in Germany? | asylg/3 | 7-е | ответ, нужная норма в ответе | отказ (нет основания) |

Язык вопроса определён верно: 40 из 40.

## Подробно по вопросам (проверка программой)

### ollama-gemma4-12b

| № | Статус | Нужная норма найдена / в ответе | Ссылки |
|---|---|---|---|
| de-3 | Answer | да / да | § 14 TzBfG, § 138 SGB III ~, § 16i SGB II |
| de-4 | Answer | да / да | § 102 StPO, § 105 StPO, § 104 StPO |
| ru-2 | Answer | да / да | § 573 BGB, § 573a BGB |
| uk-4 | Answer | да / да | § 573c BGB, § 549 BGB ~, § 543 BGB |
| uk-6 | Answer | да / да | § 10 StAG, § 9 StAG, § 10 ?, § 14 StAG, § 15 StAG, § 3 StAG, § 8 StAG |
| tr-5 | Answer | да / да | § 30 AufenthG, § 18d ?, § 18f ?, § 25 ?, § 38a ?, § 30 ?, § 27 AufenthG, § 81 AufenthG |
| en-5 | NoBasis ✗ | да / нет |  |
| ctl-1 | Answer | да / да | § 536 BGB |
| ctl-5 | NoBasis | — |  |
| nb-2 | NoBasis | — |  |
| de-1 | Answer | да / да | § 573 BGB |
| de-2 | Answer | да / да | § 1 HGB |
| de-5 | Answer | да / да | § 7a ?, § 7 SGB II, § 9 SGB II, § 93 ? |
| de-6 | Answer | да / да | § 536 BGB, § 536c BGB |
| ru-1 | Answer | да / да | § 3 BUrlG |
| ru-3 | Answer | да / да | § 263 StGB, § 41 StGB |
| ru-4 | Answer | да / да | § 19 SGB XII, § 27 SGB XII |
| ru-5 | Answer | да / да | § 9 AufenthG, § 5 AufenthG |
| ru-6 | Answer | да / да | § 517 ZPO, § 519 ZPO |
| uk-1 | Answer | да / да | § 24 AufenthG, § 60 AufenthG ~ |
| uk-2 | Answer | да / да | § 3 BUrlG |
| uk-3 | Answer | да / да | § 242 StGB, § 243 StGB, § 244 StGB, § 244a StGB, § 252 StGB |
| uk-5 | Answer | да / да | § 7 SGB II, § 7a ?, § 8 SGB II ↗, § 19 SGB II |
| tr-1 | Answer | да / да | § 573c BGB, § 549 ?, § 580a BGB, § 576 BGB, § 573d BGB |
| tr-2 | Answer | да / да | § 3 BUrlG |
| tr-3 | Answer | да / да | § 242 StGB, § 243 StGB, § 244 StGB, § 244a StGB, § 252 StGB |
| tr-4 | Answer | да / да | § 10 StAG, § 9 StAG, § 38 AufenthG, § 8 StAG |
| tr-6 | Answer | да / да | § 1 KSchG |
| en-1 | Answer | да / да | § 573c BGB, § 549 BGB ~, § 549 ?, § 555e BGB |
| en-2 | Answer | да / да | § 1 KSchG |
| en-3 | Answer | да / да | § 211 StGB |
| en-4 | Answer | да / да | § 3 AsylG |
| en-6 | Answer | да / да | § 21 EStG, § 2 EStG |
| ctl-2 | Answer | да / да | § 7 TzBfG, § 9 TzBfG |
| ctl-3 | Answer | да / да | § 22 SGB II |
| ctl-4 | Answer | да / да | § 32 EStG, § 66 EStG, § 31 EStG |
| nb-1 | NoBasis | — |  |
| nb-3 | NoBasis | — |  |
| nb-4 | Answer | да / да | § 18 StVO |
| nb-5 | NoBasis | — |  |

### ollama-gemma4-12b-check

| № | Статус | Нужная норма найдена / в ответе | Ссылки |
|---|---|---|---|
| de-3 | Answer | да / да | § 14 TzBfG, § 138 SGB III ~, § 16i SGB II |
| de-4 | Answer | да / да | § 102 StPO |
| ru-2 | Answer | да / да | § 573 BGB, § 573a BGB |
| uk-4 | Answer | да / да | § 573c BGB, § 549 BGB ~, § 576 BGB, § 543 BGB |
| uk-6 | Answer | да / да | § 10 StAG, § 9 StAG, § 10 ?, § 15 StAG, § 14 StAG, § 8 StAG |
| tr-5 | Answer | да / да | § 30 AufenthG, § 27 AufenthG, § 4 AufenthG |
| en-5 | NoBasis ✗ (со ссылками) | да / да | § 70 VwGO, § 67 OWiG |
| ctl-1 | Answer | да / да | § 536 BGB |
| ctl-5 | NoBasis (со ссылками) | — | § 66 EStG, § 21 SGB II, § 30 SGB XII, § 10 BEEG, § 11 BEEG |
| nb-2 | NoBasis | — |  |
| de-1 | Answer | да / да | § 573 BGB |
| de-2 | Answer | да / да | § 1 HGB |
| de-5 | Answer | да / да | § 7a ?, § 7 SGB II, § 9 SGB II |
| de-6 | Answer | да / да | § 536 BGB, § 536c BGB, § 536 ? |
| ru-1 | Answer | да / да | § 3 BUrlG |
| ru-3 | Answer | да / да | § 263 StGB, § 41 StGB |
| ru-4 | Answer | да / да | § 27 SGB XII, § 19 SGB XII |
| ru-5 | Answer | да / да | § 9 AufenthG |
| ru-6 | Answer | да / да | § 517 ZPO, § 519 ZPO |
| uk-1 | Answer | да / да | § 24 AufenthG |
| uk-2 | Answer | да / да | § 3 BUrlG |
| uk-3 | Answer | да / да | § 242 StGB, § 243 StGB, § 244 StGB, § 244a StGB, § 252 StGB |
| uk-5 | Answer | да / да | § 7 SGB II, § 7a ?, § 1 ?, § 93 ?, § 27 ?, § 9 SGB II, § 19 SGB II |
| tr-1 | Answer | да / да | § 573c BGB, § 549 ?, § 580a BGB, § 573d BGB |
| tr-2 | Answer | да / да | § 1 BUrlG, § 3 BUrlG |
| tr-3 | Answer | да / да | § 242 StGB, § 243 StGB, § 244 StGB, § 244a StGB, § 252 StGB |
| tr-4 | Answer | да / да | § 10 StAG, § 9 StAG, § 8 StAG |
| tr-6 | Answer | да / да | § 1 KSchG, § 4 KSchG |
| en-1 | Answer | да / да | § 573c BGB, § 549 BGB ~, § 576 BGB |
| en-2 | Answer | да / да | § 1 KSchG, § 95 ? |
| en-3 | Answer | да / да | § 211 StGB |
| en-4 | NoBasis ✗ | да / нет |  |
| en-6 | Answer | да / да | § 21 ?, § 5 ?, § 21 EStG, § 5 EStG ~, § 13 EStG, § 49 EStG |
| ctl-2 | Answer | да / да | § 7 TzBfG, § 9 TzBfG |
| ctl-3 | Answer | да / да | § 22 SGB II |
| ctl-4 | Answer | да / нет | § 24b EStG |
| nb-1 | NoBasis | — |  |
| nb-3 | OffTopic | — |  |
| nb-4 | Answer | да / да | § 18 StVO |
| nb-5 | NoBasis | — |  |
