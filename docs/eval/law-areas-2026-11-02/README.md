# Отрасли всех законов (Q18, W11) — 02.11.2026

Задание владельца: 17 отраслей, «правила + gemma + проверка»; официальную бесплатную выгрузку FNA искать не дольше
получаса; 30 законов для проверки владельцем — списком. Решение — W11 в `docs/decisions.md`.

## FNA (официальная классификация)

Поиск ~15 минут: в XML gesetze-im-internet.de номера FNA нет; в NeuRIS (rechtsinformationen.bund.de) служебные данные закона —
только сокращение, полное название и «Stand», массовой выгрузки пока нет; официальной открытой таблицы FNA не найдено.
Полный FNA есть на сторонних сайтах (buzer.de) — условия использования неясны. Номер FNA печатается в шапке изменяющих
законов в Bundesgesetzblatt — возможный будущий источник, но не готовая таблица. Поэтому — по плану.

## Как расставлено

| Откуда | Законов | Что это |
|---|---|---|
| Справочник (ручная разметка) | 43 | `LawCatalog` |
| Название | 2 283 | явные слова: «Sozialgesetzbuch», «…steuer…», «Berufsausbildung», «Approbationsordnung», «Luftverkehrs-Ordnung» … |
| Закон-основание | 902 | постановление — отрасль закона, на который больше всего ссылок в его Eingangsformel |
| Модель gemma4:12b | 2 915 | видеокарта, ~0,5 с на закон, всего ~35 мин; из них 11 «не уверена» → Sonstige |

Итог по отраслям: Sozialrecht 780, Verwaltung 664, Verkehr 644, Banken/Kapitalmarkt 609 (из них ~340 объявлений о
памятных монетах), Bildung 547, Umwelt 450, Wirtschaft 419, Steuern 392, Handel/Gesellschaft 333, Gesundheit 293,
Verfassung 209, Gerichte 175, Verteidigung 165, Zivilrecht 158, Arbeitsrecht 122, Strafrecht 87, Migration 85, Sonstige 11.

## Проверка

1. **Сверка с 43 законами справочника** (`catalog-check.md`): модель — 42 из 43 (расхождение — AsylbLG: Migration вместо
   Sozialrecht, спорный случай); правила по названию — 24 из 25 применимых (тот же AsylbLG).
2. **Выборка 1 — 100 случайных законов** (`sample-100.md`), проверил Claude Code по названию: **94 верно**. Ошибки: 3 —
   правила (Doppelbesteuerung → Verkehr: исключение «Steuerung» задело «Besteuerung»; два учебных постановления на основании
   HwO → Wirtschaft, а на основании BBiG → Bildung), 3 — модель или основание (NATOVorRV → Migration, FluLärmHopstV →
   Verkehr, MBergBGebV → Verwaltung). Правила исправлены: «Besteuerung», для постановлений название раньше закона-основания.
3. **Выборка 2 — 50 новых законов** (`sample-50.md`), после первых исправлений: **45 верно**. Ошибки: 3 — правила
   («Eisenbahn» в названиях ведомств: Bundesnetzagentur, Bundeseisenbahnvermögen; BAföG по правилу → Bildung, а в
   списке отраслей он в Sozialrecht), 2 — модель (граничный договор со Швейцарией → Migration; план ERP → Banken).
   Правила исправлены: служебное право Beamte → Verwaltung раньше предмета; Bundesnetzagentur → Wirtschaft; BAföG → Sozialrecht.

**Оценка: 139 из 150 (93 %) до исправлений по каждой выборке.** После исправлений на тех же выборках — 145 из 150, но эта
цифра завышена (правила правились по ним же). Ошибки модели — в основном на стыке отраслей (внешние отношения, граница,
поддержка экономики); такие законы видны с пометкой «automatisch zugeordnet, nicht geprüft».

## Решение владельца по 30 законам (02.11.2026)

**Владелец сам законы не проверял, а принял предложения Claude Code** по таблице ниже (оценка Claude Code — по названию
закона): 23 — как в таблице; по 7 спорным — как предложил Claude Code: PflZV остаётся
Verwaltung, BKOrgErl 2007 → Verfassung, NATOVorRV 1962 → Verteidigung (владелец: «Verfassung или Verteidigung, если такая
отрасль есть» — она есть), MBergBGebV → Wirtschaft, FluLärmHopstV → Umwelt, RheinfallVtrG CHE → Verfassung,
ERP-WiPlanErV → Wirtschaft. Все 30 в `law-areas.json` — `"source": "Reviewed"`, пометка «владелец принял предложения
Claude Code (02.11.2026)»; расчёт `classify-areas` их больше не меняет, на сайте у них нет пометки «nicht geprüft».
Это решение владельца, а не проверка юристом или самим владельцем по тексту закона.

## 30 законов на проверку владельцу

Из 150 проверенных: 7 спорных или ошибочных (вверху), 10 — модель, 8 — название, 5 — закон-основание. Если отрасль
неверна — достаточно написать номер и верную отрасль: запись в `src/GesetzPortal.Infrastructure/Areas/law-areas.json`
получит `"source": "Reviewed"`, и расчёт её больше не тронет.

| № | Закон | Название (начало) | Отрасль сейчас | Откуда | Оценка Claude Code |
|---|---|---|---|---|---|
| 1 | [PflZV](/de/gesetze/pflzv) | Verordnung über einen Vorschuss bei der Inanspruchnahme von Familienpflegezeit oder Pflegezeit | Verwaltung | закон-основание (bbesg) | верно для Beamte (основание — BBesG), но тема — уход за родственниками |
| 2 | [BKOrgErl 2007](/de/gesetze/bkorgerl-2007) | Organisationserlass der Bundeskanzlerin | Verwaltung | модель | спорно: организация правительства — Verfassung или Verwaltung |
| 3 | [NATOVorRV 1962](/de/gesetze/natovorrv-1962) | Verordnung über die Gewährung von Vorrechten und Befreiungen an internationale Bedienstete der Nordatlantikver… | Migration | модель | спорно: привилегии сотрудников НАТО — скорее Verfassung (внешние отношения) или Verteidigung |
| 4 | [MBergBGebV](/de/gesetze/mbergbgebv) | Besondere Gebührenverordnung des Bundesministeriums für Wirtschaft und Energie für den Zuständigkeitsbereich M… | Verwaltung | закон-основание (bgebg) | спорно: сборы за добычу на морском дне — Verwaltung или Wirtschaft |
| 5 | [FluLärmHopstV](/de/gesetze/flulaermhopstv) | Verordnung über die Festsetzung des Lärmschutzbereichs für den militärischen Flugplatz Hopsten | Verkehr | модель | спорно: защита от шума — скорее Umwelt |
| 6 | [RheinfallVtrG CHE](/de/gesetze/rheinfallvtrg-che) | Gesetz zu dem Vertrag vom 23. November 1964 zwischen der Bundesrepublik Deutschland und der Schweizerischen Ei… | Migration | модель | ошибка: граница с Швейцарией — Verfassung (территория) |
| 7 | [ERP-WiPlanErV](/de/gesetze/erp-wiplanerv) | Verordnung über die Erweiterung des Anwendungsbereichs des ERP-Wirtschaftsplangesetzes 2024 | Banken, Kapitalmarkt | закон-основание (erpwiplang-2026) | спорно: план ERP — скорее Wirtschaft (поддержка экономики) |
| 8 | [WZG§35GBRBek 1991](/de/gesetze/wzg-35gbrbek-1991) | Bekanntmachung zu § 35 des Warenzeichengesetzes | Handel, Gesellschaft | модель | верно |
| 9 | [Berlin/BonnG](/de/gesetze/berlin-bonng) | Gesetz zur Umsetzung des Beschlusses des Deutschen Bundestages vom 20. Juni 1991 zur Vollendung der Einheit De… | Verfassung | модель | верно |
| 10 | [KOVZusVtrAUTG](/de/gesetze/kovzusvtrautg) | Gesetz zu dem Zusatzvertrag vom 7. Februar 1969 zur Durchführung und Ergänzung des Vertrags vom 7. Mai 1963 zw… | Sozialrecht | модель | верно |
| 11 | [KSG](/de/gesetze/ksg) | Bundes-Klimaschutzgesetz | Umwelt, Landwirtschaft | модель | верно |
| 12 | [SchErsRÄndG](/de/gesetze/schersraendg) | Gesetz zur Änderung schadensersatzrechtlicher Vorschriften | Zivilrecht | модель | верно |
| 13 | [AltfAbwG](/de/gesetze/altfabwg) | Gesetz zur beschleunigten Abwicklung einiger Altforderungen | Banken, Kapitalmarkt | модель | верно |
| 14 | [VKFVÄndBek 2023](/de/gesetze/vkfvaendbek-2023) | Bekanntmachung der Änderung des Kostensatzes nach § 20 der Verwaltungskostenfeststellungsverordnung | Sozialrecht | модель | верно |
| 15 | [BKMBek](/de/gesetze/bkmbek) | Bekanntmachung der Bezeichnung der Beauftragten der Bundesregierung für Kultur und Medien | Verwaltung | модель | верно |
| 16 | [BioAbfV](/de/gesetze/bioabfv) | Verordnung über die Verwertung von Bioabfällen auf Böden | Umwelt, Landwirtschaft | модель | верно |
| 17 | [FStrPrivFinG](/de/gesetze/fstrprivfing) | Gesetz über den Bau und die Finanzierung von Bundesfernstraßen durch Private | Verkehr | модель | верно |
| 18 | [GlasblAusbV](/de/gesetze/glasblausbv) | Verordnung über die Berufsausbildung zum Glasbläser/zur Glasbläserin | Bildung, Kultur | название | верно |
| 19 | [BBVAnpG98Art4uaBek](/de/gesetze/bbvanpg98art4uabek) | Bekanntmachung nach Artikel 4 Abs. 2 des Bundesbesoldungs- und -versorgungsanpassungsgesetzes 1998 und nach § … | Verwaltung | название | верно |
| 20 | [RHiStAbkITADV](/de/gesetze/rhistabkitadv) | Verordnung zur Durchführung des Abkommens zwischen dem Deutschen Reich und dem Königreich Italien über Amts- u… | Steuern und Abgaben | название | верно |
| 21 | [DüngMSaatGVerlG](/de/gesetze/duengmsaatgverlg) | Gesetz zur Verlängerung des Gesetzes zur Sicherung der Düngemittel- und Saatgutversorgung | Umwelt, Landwirtschaft | название | верно |
| 22 | [ElmV](/de/gesetze/elmv) | Verordnung über die Verwendung von Extraktionslösungsmitteln bei der Herstellung von Lebensmitteln | Gesundheit | название | верно |
| 23 | [ErbStDV](/de/gesetze/erbstdv) | Erbschaftsteuer-Durchführungsverordnung | Steuern und Abgaben | название | верно |
| 24 | [BMMAusbV](/de/gesetze/bmmausbv) | Verordnung über die Berufsausbildung zum Biologiemodellmacher und zur Biologiemodellmacherin | Bildung, Kultur | название | верно |
| 25 | [11. RAG](/de/gesetze/11-rag) | Elftes Gesetz über die Anpassung der Renten aus den gesetzlichen Rentenversicherungen sowie über die Anpassung… | Sozialrecht | название | верно |
| 26 | [BioMatHintV](/de/gesetze/biomathintv) | Verordnung über die Hinterlegung von biologischem Material in Patent- und Gebrauchsmusterverfahren | Handel, Gesellschaft | закон-основание (patg) | верно |
| 27 | [AntarktUmwSchProtAG§6Abs5V](/de/gesetze/antarktumwschprotag-6abs5v) | Verordnung über Zusammensetzung, Berufung und Verfahren einer unabhängigen Kommission wissenschaftlicher Sachv… | Umwelt, Landwirtschaft | закон-основание (antarktumwschprotag) | верно |
| 28 | [TPG-GewV](/de/gesetze/tpg-gewv) | Verordnung über die Anforderungen an Qualität und Sicherheit der Entnahme von Geweben und deren Übertragung na… | Gesundheit | закон-основание (tpg) | верно |
| 29 | [BSchuWV](/de/gesetze/bschuwv) | Verordnung zur Übertragung von Aufgaben nach dem Bundesschuldenwesengesetz | Steuern und Abgaben | закон-основание (bschuwg) | верно |
| 30 | [BAFABGebV](/de/gesetze/bafabgebv) | Besondere Gebührenverordnung des Bundesministeriums für Wirtschaft und Energie für individuell zurechenbare öf… | Wirtschaft, Energie | закон-основание (gewo) | верно |

Ссылки ведут на страницу закона на локальном сайте (`dotnet run --project src\GesetzPortal.Web`, http://localhost:5161).

## Повторить

```powershell
dotnet run --project tools\GesetzPortal.Eval -- classify-areas src\GesetzPortal.Infrastructure\Areas\law-areas.json catalog   # сверка с 43
dotnet run --project tools\GesetzPortal.Eval -- classify-areas src\GesetzPortal.Infrastructure\Areas\law-areas.json           # все (ответы модели и проверенное сохраняются)
dotnet run --project src\GesetzPortal.Importer -- --Import:GlossaryOnly=true --Import:ExitAfterRun=true                         # файл → база
```
