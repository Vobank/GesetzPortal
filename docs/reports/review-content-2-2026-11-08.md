# Проверка свежим взглядом, второй заход — 08.11.2026

Задание владельца: «Тем же способом — отдельные проверяющие, каждую находку перепроверяешь по базе: 43 письма (обучение);
глоссарий (300 терминов); переводы заголовков ядра (22 закона) — выборка 300 штук. Явные ошибки исправь и запиши, спорное —
отдельным списком». Без платного API.

Семь отдельных проверяющих (письма — 2, глоссарий — 3, заголовки — 2), не видевших, как писались тексты; каждую явную
ошибку я перепроверил по тексту нормы в базе перед правкой. Выборка заголовков — 300 случайных переводов на русский из 22
законов ядра (`setseed 0.20261108`).

## Итог

| Что | Проверено | Явных ошибок (найдено → исправлено) | Спорных |
|---|---|---|---|
| Письма | 43 письма: все утверждения de и ru, образцы, ≈ 500 ссылок на нормы, суммы и даты | 5 → 5 | 8 |
| Глоссарий | 300 терминов (у 30 — 11 языков) | 11 → 11 | 42 |
| Заголовки ядра | выборка 300 | 8 → 6 (+ та же ошибка ещё в 54 заголовках ядра) | 18 |

**Две системные находки в переводах заголовков (решает владелец):**

1. **Приписанный путь раздела.** В переводах названий разделов модель добавила то, чего нет в немецком: «Первая книга. Общие
   положения. Девятый раздел. Арест…» вместо «Арест…», «IX. Прочие положения…». Всего таких переводов 340:
   **в ядре — 56, исправлены все** (обрезан приписанный путь, проверено, что остаток соответствует немецкому);
   **вне ядра — 284, не трогал** (задание — ядро). Могу исправить так же — бесплатно, одной транзакцией.
2. **Betreuung → «опека».** Почти все ~35 заголовков раздела BGB о правовом попечении над взрослыми (Betreuung,
   Betreuer, Betreuungsgericht) переведены словом «опека/опекун», хотя опека — это Vormundschaft (над детьми); заголовки
   разделов при этом говорят «попечение». Два проверяющих отметили это как ошибку (86510, 86524). Не правил: это выбор
   термина для всего раздела, и правка двух заголовков сделала бы его ещё непоследовательнее. **Предложение:** везде
   «правовое попечение / попечитель / суд по делам попечения (Betreuungsgericht)» — после вашего «да» поменяю все разом.

## Исправлено

### Письма

| Письмо | Что было не так и что сделано |
|---|---|
| jobcenter-einladung | Добавлено: три неявки подряд → «nicht erreichbar», право на пособие прекращается, месяц без Regelbedarf, только жильё; личная явка в этот месяц — «досягаем» (§ 7b Abs. 4, § 32 Abs. 3 SGB II); нормы добавлены. |
| bescheid | Три месяца за границей и месяц на Wiedereinsetzung — только в делах социального суда (SGG); налоги и Kindergeld — месяц (§ 110 AO); иначе (Wohngeld, ведомство по делам иностранцев) — две недели (§ 60 Abs. 2 VwGO); норма ao 110 2. |
| abh-anhoerung-ablehnung | de: исключение из переноса на рабочий день — только если ведомство назвало день «со ссылкой на это правило» (§ 31 Abs. 3 S. 2 VwVfG), как в ru. |
| krankenkasse-beitragsbescheid | Ставка страхования по уходу 3,4 % → 3,6 % (PBAV 2025 § 1 Abs. 1; в § 55 SGB XI осталась старая цифра — ставку меняет постановление); норма pbav-2025 1 1. |
| mahnbescheid | Образец: пошлина 36,00 € → 38,00 € (GKG, Kostenverzeichnis Nr. 1100: «mindestens 38,00 €»). |

### Глоссарий

Перенесено в базу (`GlossaryOnly`).

| Термин | Что было не так и что сделано |
|---|---|
| Kündigung | es: «con preaviso» → «extinción unilateral del contrato (denuncia)» — Kündigung бывает и без срока (§ 626 BGB). |
| Untervermietung | «meist» убрано: без разрешения арендодателя нельзя (§ 540 Abs. 1 BGB); добавлено право требовать разрешения (§ 553 BGB). |
| Arbeitsunfähigkeit | Застрахованные в gesetzliche Krankenkasse справку больше не сдают — работодатель получает её электронно (§ 5 Abs. 1a EntgFG). |
| Karenzzeit | Норма sgb-ii/12 → sgb-ii/22: льготный год — только для жилья, до 1,5 нормы; своё жильё не считается имуществом (§ 22 Abs. 1, § 12 SGB II). |
| Ausweisung | ru: «(выдворение)» — это Abschiebung; теперь «решение о высылке (лишение права на пребывание)». |
| Ankunftsnachweis | По § 63a AsylG (GEAS): выдаётся при регистрации ходатайства и действует до его формальной подачи. |
| Dublin-Verfahren | Норма asylg/29 → asylg/34a; определение — по VO (EU) 2024/1351 (бывший Dublin III), возможна передача в другую страну. |
| Unzulässiger Asylantrag | Пример «другая страна компетентна» убран (его нет в § 29 AsylG); теперь — защита уже предоставлена в другой стране ЕС или безопасная третья страна. |
| Finanzamt | Норма ao/17 (о местной подсудности) → fvg/2 (Finanzämter — местные органы). |
| Grundrechte | «права каждого человека» → большинство — каждого, некоторые (Art. 8, 9, 11, 12 GG) — только немцев. |
| Sorgerecht | ru: «(опека)» → «(родительские права и обязанности)»: опека — Vormundschaft, другой институт. |

### Переводы заголовков

Правка в базе одной транзакцией; старые значения — в копии (`titles-before-fix-2026-11-08.json` в рабочей папке сессии),
резервная копия всех переводов `data/title-translations.jsonl.gz` выгружена заново (80 930), «паспорта» поиска пересчитаны
локально (bge-m3, 751 изменённый).

| Id | Немецкий | Было | Стало | Почему |
|---|---|---|---|---|
| 103867 | Geschäftsbesorgungsvertrag | Договор об оказании услуг | Договор о ведении дел | Geschäftsbesorgungsvertrag ≠ договор оказания услуг (Dienstvertrag) |
| 84943 | Übergangsregelung zum Chancen-Aufenthaltsrecht | Переходное положение о праве на пребывание «Шанс | Переходное положение о праве на пребывание «Шанс» | обрезана кавычка |
| 104027 | Grundsicherungsgeld | Базовое пособие по безработице (Grundsicherungsgeld) | Базовое пособие для ищущих работу (Grundsicherungsgeld) | не пособие по безработице (это Arbeitslosengeld, SGB III) |
| 88709 | Internationale Gerichte; nationale Untersuchungsausschüsse | Международные суды; национальные следственные комитеты | Международные суды; национальные парламентские комиссии по расследованию | Untersuchungsausschuss — парламентская комиссия |

И ещё 56 заголовков разделов ядра (StPO — 40, GG — 7, EStG — 7, StVO — 2), где обрезан приписанный путь
(в выборке — 104241 и 103772), например:

- gg: «IV. Бундесрат» → «Бундесрат»
- gg: «V. Федеральный президент» → «Федеральный президент»
- gg: «VI. Федеральное правительство» → «Федеральное правительство»
- gg: «IX. Судебная власть» → «Судебная власть»
- gg: «X. Финансовая система» → «Финансовая система»
- gg: «XI. Переходные и заключительные положения» → «Переходные и заключительные положения»

## Спорное — решает владелец

Не явная ошибка, а неполнота, упрощение или выбор слова. Предложение — от проверяющего; ничего не менял.

### Письма

| Где | Язык | Что | Предложение |
|---|---|---|---|
| jobcenter-leistungsminderung | both | Для неявок не упомянут § 7b Abs. 4 SGB II: после третьей неявки подряд выплата Regelbedarf прекращается полностью (не «не больше 30 %»). Исключение названо только для отказа от работы (§ 31a Abs. 7). Упрощение может ввести в заблуждение. | Bei einem Meldeversäumnis dauert sie einen Monat. Nach dem dritten versäumten Termin hintereinander entfällt der Regelbedarf ganz, weil Sie dann als nicht erreichbar gelten. |
| anhoerung | both | В отправителях названа Familienkasse, но по Kindergeld действует AO: обжалование называется Einspruch (как правильно сказано в письме familienkasse-kindergeld-bescheid), а не Widerspruch по SGG. Для части читателей текст неверен. | Gegen den späteren Bescheid können Sie innerhalb eines Monats Widerspruch einlegen, beim Kindergeld heißt er Einspruch. |
| jobcenter-kostensenkung | both | Исключения из Karenzzeit названы не все: по § 22 Abs. 1 S. 8 SGB II льготный период не действует и при превышении установленного потолка за м², и если плата выше допустимой по Mietpreisbremse (§§ 556d–556g BGB). В действиях Mietpreisbremse упомянута, но без того, что льготный период тогда не применяется. | Ausnahmen: Ist die Miete mehr als eineinhalbmal so hoch wie angemessen, liegt sie über einer festgelegten Obergrenze pro Quadratmeter oder über der Mietpreisbremse, wird der Teil darüber auch in der Karenzzeit nicht übernommen. |
| finanzamt-steuerbescheid | both | По образцу это 2026 год: 07.03.2026 — суббота. По устойчивой практике BFH (IX R 68/98) § 108 Abs. 3 AO применяется и к фикции вручения: если четвёртый день — суббота, воскресенье или праздник, вручение переносится на следующий рабочий день (09.03.2026), и срок истекает 09.04.2026. Пример не опасен (7 апреля раньше), но учит неверному расчёту. Судебную практику по базе проверить нельзя. | Взять пример без выходных, например: „Beispiel: Zur Post gegeben am Montag, 9. März, bekannt gegeben am Freitag, 13. März. Der Einspruch muss bis zum 13. April beim Finanzamt sein.“ (RU соответственно: «сдано на почту в понедельник 9 марта — считается врученным в пятницу 13 марта; возражение — до 13 апреля включительно»). |
| gerichtsvollzieher | both | Передан только случай § 882c Abs. 1 Nr. 3. Не сказано, что внесение в Schuldnerverzeichnis назначают сразу, без месячного срока, если по декларации взыскание очевидно не приведёт к полному удовлетворению (Nr. 2) — на практике частый случай. Читатель может решить, что месяц есть всегда. | DE: „Zeigt die Vermögensauskunft, dass eine Vollstreckung den Gläubiger offensichtlich nicht voll befriedigen kann, wird die Eintragung sofort angeordnet. Sonst wird sie angeordnet, wenn Sie nicht innerhalb eines Monats die volle Zahlung nachweisen. Das gilt nicht, solange ein Zahlungsplan läuft.“ RU: «Если из декларации видно, что взыскание явно не покроет долг, внесение в реестр назначают сразу. Иначе — если в течение месяца не подтвердить полн |
| meldebehoerde-auskunftssperre | both | Meldebehörde — орган земли/коммуны; к ней применяется земельный закон об административной процедуре, а не федеральный VwVfG (§ 1 Abs. 3 VwVfG). Ссылка на федеральный § 41 Abs. 2 формально неточна, а земельная редакция (срок фикции) по базе не проверяема. | DE: „Ein Brief per Post gilt in der Regel am vierten Tag nach der Aufgabe zur Post als bekannt gegeben; maßgeblich ist das Verwaltungsverfahrensgesetz Ihres Landes.“ RU: «Письмо по почте, как правило, считается полученным на четвёртый день после сдачи на почту; решающее значение имеет закон об административной процедуре вашей федеральной земли.» |
| zeugenfragebogen | de | «verwandt» без ограничения шире закона: право отказа — у родственников по прямой линии, по боковой до 3-й степени, у свойственников до 2-й степени, у супругов/партнёров (и бывших). Пояснение и actions[1] уточняют («nahe Verwandte», «eng verwandt»), но сам образец может ввести в заблуждение (двоюродные братья права не имеют). | „Sind Sie mit der Person, die gefahren ist, verlobt, verheiratet, verpartnert, nah verwandt oder verschwägert (§ 52 StPO), können Sie die Aussage verweigern.“ |
| vorladung-polizei | de | То же: «verwandt» без ограничения степени шире § 52 StPO; свойство (Schwägerschaft) не упомянуто. | „Sind Sie mit der beschuldigten Person verlobt, verheiratet, verpartnert, nah verwandt oder verschwägert (§ 52 StPO), haben Sie ein Zeugnisverweigerungsrecht.“ |

### Глоссарий

| Где | Язык | Что | Предложение |
|---|---|---|---|
| Außerordentliche Kündigung | de | Определение приравнивает außerordentliche к fristlose. В Mietrecht есть außerordentliche Kündigung mit gesetzlicher Frist (§ 573d, § 540 Abs. 1 S. 2 BGB) — со сроком и без «важной причины». Для жильцов вводит в заблуждение. | Kündigung außerhalb der ordentlichen Kündigung; meist aus wichtigem Grund ohne Einhaltung einer Kündigungsfrist (fristlos, § 626 BGB; für Mietverhältnisse § 543 BGB), in gesetzlich geregelten Fällen auch mit gesetzlicher Frist (z. B. § 573d BGB). |
| Asylantrag | de | В текущей редакции (с 31.10.2026, после реформы GEAS) § 13 AsylG больше не определяет Asylantrag (фразы «Mit jedem Asylantrag wird … beantragt» в нём нет); легальное определение теперь в § 1 Abs. 1 AsylG. § 13 содержит только ограничение и место подачи. Ссылку лучше дать на § 1 Abs. 1 (и § 13 Abs. 1 для ограничения). | Antrag auf Schutz vor politischer Verfolgung (Asylberechtigung, Art. 16a GG) und auf internationalen Schutz nach der Verordnung (EU) 2024/1347 (§ 1 Abs. 1 AsylG); er kann auf den internationalen Schutz beschränkt werden (§ 13 Abs. 1 AsylG). Norm: asylg/1 |
| Abschiebung | it | «espulsione» в итальянском — прежде всего решение о высылке, т. е. ближе к Ausweisung (§ 53 AufenthG), отдельному институту. Abschiebung — принудительное исполнение обязанности выезда; точнее «accompagnamento coattivo alla frontiera». Риск ложного друга. | allontanamento coattivo (accompagnamento coattivo alla frontiera) |
| Abschiebung | ro | «expulzare» в румынском праве — отдельная мера (в т. ч. уголовно-правовая), ближе к Ausweisung; пояснение в скобках сбивает. Основной вариант «îndepărtare forțată» верен. | îndepărtare forțată (sub escortă) |
| Erhöhtes Beförderungsentgelt | de | Упрощение: (1) EBE взимается и при непредъявлении/непогашении билета; (2) сумма может быть выше 60 € — двойная стоимость проезда, если она больше; (3) при забытом личном проездном снижается до 7 €. | Zusätzliches Entgelt, wenn der Fahrgast in Straßenbahn, Obus oder Linienbus keinen gültigen Fahrausweis hat, ihn nicht entwertet oder nicht vorzeigt; bis zu 60 Euro oder das Doppelte des Fahrpreises, wenn dieses höher ist; bei nachträglich nachgewiesener persönlicher Zeitkarte 7 Euro (§ 9 BefBedV). |
| Fristende | de | Правило о выходных и праздниках не в § 188, а в § 193 BGB (для ведомств — § 31 Abs. 3 VwVfG). Указанная норма покрывает только первую часть определения. | Letzter Tag einer Frist (§ 188 BGB); fällt er auf einen Sonnabend, Sonntag oder Feiertag, endet die Frist am nächsten Werktag (§ 193 BGB, § 31 Abs. 3 VwVfG). |
| Bekanntgabe | ru | «вручение» смешивает Bekanntgabe с Zustellung (термин «Zustellung» — «официальное вручение»). Различие важно для сроков: Widerspruch — от Bekanntgabe, Klage — от Zustellung Widerspruchsbescheid. | доведение решения до сведения (уведомление о решении) |
| Eilverfahren | de | Самый частый Eilverfahren против Bescheid — заявление о восстановлении/назначении aufschiebende Wirkung по § 80 Abs. 5 VwGO; § 123 к этим случаям прямо не применяется. Определение направляет только на einstweilige Anordnung. | Gerichtliches Verfahren des vorläufigen Rechtsschutzes in dringenden Fällen: Antrag auf Anordnung oder Wiederherstellung der aufschiebenden Wirkung (§ 80 Abs. 5 VwGO) oder auf einstweilige Anordnung (§ 123 VwGO). |
| Wiedereinsetzung in den vorigen Stand | de | Неточно: наверстывается не срок, а пропущенное действие, и оно считается своевременным; нужен Antrag в течение двух недель после устранения препятствия, предел — один год. Без этого читатель может решить, что срок продлевается сам. | Auf Antrag wird eine ohne Verschulden versäumte gesetzliche Frist so behandelt, als sei sie gewahrt; Antrag und versäumte Handlung innerhalb von zwei Wochen nach Wegfall des Hindernisses, höchstens ein Jahr nach Fristende (§ 32 VwVfG). |
| Zwangsgeld | ru | Zwangsgeld — средство принуждения к исполнению обязанности (Beugemittel), а не наказание; «штраф» по-русски — санкция за правонарушение (ср. Geldbuße). Возможна путаница. | принудительный денежный платёж (Zwangsgeld) |
| Ausweisung | de | Упрощение: в § 53 кроме общественной безопасности — свободный демократический строй и иные значимые интересы, и обязательное взвешивание интересов; без перевеса публичного интереса высылки нет. | Behördliche Entscheidung, die den rechtmäßigen Aufenthalt beendet, wenn der Aufenthalt die öffentliche Sicherheit und Ordnung oder andere erhebliche Interessen gefährdet und die Interessenabwägung für die Ausreise spricht. |
| Ruhepause | de | Неполно: при работе свыше 9 часов — 45 минут; перерыв можно делить на части по 15 минут, т. е. отдельная Ruhepause не обязательно ≥ 30 минут. | Im Voraus feststehende Unterbrechung der Arbeit: insgesamt mindestens 30 Minuten bei mehr als sechs und 45 Minuten bei mehr als neun Stunden Arbeit, teilbar in Abschnitte von mindestens 15 Minuten. |
| Probezeit | de | § 622 Abs. 3 ограничивает шестью месяцами не сам испытательный срок, а действие сокращённого срока уведомления в две недели. | Vereinbarte Erprobungszeit zu Beginn des Arbeitsverhältnisses; in den ersten höchstens sechs Monaten kann mit einer Frist von zwei Wochen gekündigt werden. |
| Fiktionsbescheinigung | de | Неполно: справка по § 81 Abs. 5 удостоверяет действие заявления в целом — и продолжение действия титула (Abs. 4, в т. ч. при заявлении на другой титул), и фикцию разрешённого пребывания или отсрочки депортации (Abs. 3). | Bescheinigung über die Wirkung eines Antrags auf einen Aufenthaltstitel: Bis zur Entscheidung gilt der Aufenthalt als erlaubt bzw. der bisherige Titel als fortbestehend. |
| Blaue Karte EU | de | Неполно: § 18g Abs. 2 допускает голубую карту и для IT-специалистов без диплома при трёхлетнем опыте. | Aufenthaltstitel für Fachkräfte mit akademischer Ausbildung (oder IT-Spezialisten mit mindestens drei Jahren Berufserfahrung) und einem Mindestgehalt. |
| Daueraufenthalt-EU | de | Вводит в заблуждение: титул выдаёт Германия, как вид на жительство он действует только в Германии; в других странах ЕС даёт лишь облегчённое получение их ВНЖ. | Unbefristeter Aufenthaltstitel nach fünf Jahren rechtmäßigem Aufenthalt, der zusätzlich die Weiterwanderung in andere EU-Staaten erleichtert. |
| Lebensunterhalt sichern | de | Пропущен обязательный элемент легального определения — достаточная медицинская страховка. | Fähigkeit, den Lebensunterhalt einschließlich ausreichenden Krankenversicherungsschutzes ohne Inanspruchnahme öffentlicher Mittel zu bestreiten. |
| Bedarfsgemeinschaft | de | Упрощение: состав определяется перечнем § 7 Abs. 3 (erwerbsfähige Leistungsberechtigte, супруг/партнёр, незамужние дети до 25 и др.); критерий «einstehen» относится только к незарегистрированным партнёрам. | Erwerbsfähige Leistungsberechtigte und die mit ihnen im Haushalt lebenden Partner und unverheirateten Kinder unter 25 Jahren, deren Bedarf gemeinsam berechnet wird. |
| Sozialhilfe | de | Сужено: социальная помощь включает также Hilfen zur Gesundheit, Hilfe zur Pflege и др., а не только средства к жизни и не только для нетрудоспособных. | Staatliche Leistungen nach dem SGB XII, u. a. Hilfe zum Lebensunterhalt und Grundsicherung für nicht erwerbsfähige Menschen sowie Hilfe zur Pflege und zur Gesundheit. |
| Krankenversicherung | de | § 5 SGB V регулирует только обязательность страхования (кто застрахован), а не понятие; к тому же GKV в основном предоставляет помощь в натуральной форме, а не «несёт расходы». | Gesetzliche Versicherung, die bei Krankheit Leistungen der Krankenbehandlung erbringt; § 5 SGB V regelt, wer pflichtversichert ist. |
| Teilzeitarbeit | both | Определение взято из § 2 TzBfG, а § 8 — право требовать сокращения времени. В ru «неполный рабочий день» уже понятия: Teilzeit — сокращённое недельное время (может быть меньше дней); точнее «неполное рабочее время». | ru: работа на условиях неполного рабочего времени; norm: tzbfg/2 (или оставить § 8 как норму о праве на сокращение) |
| Wohnsitzauflage | de | § 12a — «Wohnsitzregelung» для лиц с международной защитой и некоторых гуманитарных титулов (на три года); Wohnsitzauflage в узком смысле — побочное условие (§ 12 Abs. 2, § 61 Abs. 1d). Определение не говорит, к кому и на какой срок относится обязанность по § 12a. | Verpflichtung, den Wohnsitz in einem bestimmten Land oder Ort zu nehmen – insbesondere für Schutzberechtigte für drei Jahre nach Anerkennung (§ 12a AufenthG). |
| Offensichtlich unbegründeter Asylantrag | de | Определение даёт только последствия, а не основание: теперь — необоснованное ходатайство при обстоятельствах Art. 42 Abs. 1 VO 2024/1348; в части случаев срок выезда вообще не даётся. | Unbegründeter Asylantrag, der wegen eines der Umstände nach Art. 42 Abs. 1 VO (EU) 2024/1348 (z. B. sicherer Herkunftsstaat, Täuschung) als offensichtlich unbegründet abgelehnt wird; Folge: verkürzte oder keine Ausreisefrist und kurze Rechtsschutzfristen. |
| Sozialgericht | de | Нет ссылки на норму; подсудность социальных судов — § 51 SGG (закон есть в базе). | norm: sgg/51 |
| Gewährleistung | ru | «Гарантия» по-русски обычно означает добровольную гарантию продавца/изготовителя (в BGB это отдельная Garantie, § 443), а Gewährleistung — законные права при недостатках. Возможна путаница институтов. | права покупателя при недостатках товара (по закону) |
| Mahnbescheid | ru | В праве РФ «судебный приказ» сам является исполнительным документом; Mahnbescheid — нет: исполнительным становится только Vollstreckungsbescheid после отсутствия возражения. Перевод может создать ложное впечатление, что взыскание уже разрешено. | судебное требование об уплате долга (Mahnbescheid, ещё не исполнительный документ) |
| Widerspruch gegen den Mahnbescheid | ru | Та же проблема, что у Mahnbescheid: «судебный приказ» в русском понимании — уже исполнительный документ. Перевод стоит согласовать с исправленным переводом Mahnbescheid. | возражение против судебного требования об уплате (Mahnbescheid) |
| Prozesskostenhilfe | de | Сужено: PKH покрывает «Kosten der Prozessführung» (включая собственного адвоката), может быть с рассрочкой, и требует шансов на успех и отсутствия Mutwilligkeit. | Staatliche Unterstützung für die Kosten eines Gerichtsverfahrens (Gerichts- und eigene Anwaltskosten) bei geringem Einkommen, wenn die Sache hinreichende Aussicht auf Erfolg hat. |
| Verwaltungsgericht | de | Слишком широко: не для конституционных споров и не для споров, переданных другим судам (социальные — Sozialgericht, напр. Jobcenter; налоговые — Finanzgericht). Для аудитории сайта это важно. | Gericht der ersten Instanz für öffentlich-rechtliche Streitigkeiten, soweit sie nicht anderen Gerichten (z. B. Sozial- oder Finanzgericht) zugewiesen sind. |
| Fahrverbot | de | Срок 1–3 месяца — только для Fahrverbot по § 25 StVG (Bußgeldverfahren); как дополнительное наказание по уголовному делу (§ 44 StGB) — до шести месяцев. Общее определение термина неполно. | Verbot, für eine bestimmte Zeit Kraftfahrzeuge zu führen; im Bußgeldverfahren ein bis drei Monate (§ 25 StVG), bei Straftaten bis sechs Monate (§ 44 StGB). |
| Fahreignungsregister | de | Реестр как таковой (ведение KBA, назначение) регулирует § 28 StVG; § 4 — система баллов. Ссылка допустима, но точнее § 28. | norm: stvg/28 |
| Trunkenheit im Verkehr | de | § 316 StGB охватывает и другие одурманивающие средства (наркотики), а не только алкоголь. | Führen eines Fahrzeugs trotz Fahruntüchtigkeit infolge von Alkohol oder anderen berauschenden Mitteln. |
| Strafaussetzung zur Bewährung | de | Auflagen не обязательны: суд «может» их назначить; суть — отсрочка исполнения на испытательный срок. | Aussetzung der Vollstreckung einer Freiheitsstrafe zur Bewährung, gegebenenfalls mit Auflagen und Weisungen. |
| Gesundheitsversorgung für Asylsuchende | de | Неполно: также роды, прививки и профилактические осмотры; для несовершеннолетних — полный объём по §§ 47–52 SGB XII (Abs. 4). | Behandlung akuter Erkrankungen und Schmerzen, Schutzimpfungen und Vorsorge, Hilfe bei Schwangerschaft und Geburt; Minderjährige erhalten Leistungen wie in der Sozialhilfe. |
| Unterhalt | de | Определение через само слово и сужено: Unterhalt — также между супругами и после развода (§§ 1360, 1361, 1569 BGB). Как общее определение термина неполно. | Leistungen zur Deckung des Lebensbedarfs, die Verwandte in gerader Linie (§ 1601 BGB) und Ehegatten einander schulden. |
| Ehegattensplitting | de | Неточная формулировка: удваивается не доход, а налог, рассчитанный на половину общего дохода. | Verfahren, bei dem die Steuer für die Hälfte des gemeinsamen zu versteuernden Einkommens der Ehegatten berechnet und dann verdoppelt wird. |
| Zeugnisverweigerungsrecht | ru | Почти совпадает с переводом Aussageverweigerungsrecht («право не давать показаний»), хотя это разные права: свидетеля-родственника и обвиняемого. Читатель не различит. | право свидетеля (родственника обвиняемого) отказаться от дачи показаний |
| Führungszeugnis | ru | Führungszeugnis отражает содержимое реестра и может содержать судимости; «справка об отсутствии судимости» предрешает результат. | справка о наличии или отсутствии судимости (выписка из Федерального центрального реестра) |
| Jugendamt | ru | Jugendamt отвечает за помощь детям и молодёжи (включая защиту детей, Kindeswohl); «молодёжь» по-русски не охватывает детей. | ведомство по делам детей и молодёжи (Jugendamt) |
| Rechtsberatung | de | Ссылки нет, хотя определение почти дословно опирается на § 2 Abs. 1 RDG (есть в базе). | norm: rdg/2 |
| Rechtsanwalt | de | Ссылки нет, хотя определение дословно повторяет § 3 Abs. 1 BRAO (есть в базе). | norm: brao/3 |
| Standesamt | de | Ссылки нет, хотя Standesamt определён в § 1 Abs. 2 PStG (есть в базе). | norm: pstg/1 |

### Заголовки (включая Betreuung — 86510, 86524)

| Где | Язык | Что | Предложение |
|---|---|---|---|
| 88775 | ru | Termin здесь — дата (день) заседания, а не «срок». «Назначение срока» звучит как период времени. Кроме того, пропущено «главного» (Hauptverhandlung). Termin => «срок» встречается и в других заголовках StPO. | Назначение даты главного судебного разбирательства |
| 86798 | ru | § 1997 отсылает к § 210 BGB, а это Ablaufhemmung: срок не может истечь раньше определённого момента, его течение не останавливается. «Приостановление течения» соответствует Hemmung (§ 209), это другой механизм. | Приостановление истечения срока |
| 86344 | ru | Дословная калька: Heilung в праве — это устранение порока (конвалидация) недействительного брака, а «исцеление» в русском юридическом языке не употребляется и звучит как медицинский термин. | Последствия недействительных браков несовершеннолетних и устранение их недействительности |
| 88507 | ru | Totschlag переведено просто как «Убийство», при этом Mord (88506) — «Убийство при отягчающих обстоятельствах». Без уточнения читатель не видит, что § 212 — основной состав без признаков Mord. | Убийство (без признаков Mord) |
| 88782 | ru | Angeklagter (после открытия основного производства) по-русски — «подсудимый», а «обвиняемый» соответствует Beschuldigter/Angeschuldigter. В базе Angeklagter переводится непоследовательно: то «обвиняемый», то «подсудимый». | Непосредственный вызов подсудимым |
| 104177 | ru | Umzugsgut — это любое имущество, которое перевозят при переезде, в том числе офисном или производственном; «домашнее имущество» сужает смысл. | Перевозка имущества при переезде |
| 86513 | ru | Betreuung переведена как «опека», хотя заголовки разделов BGB переводят её как «попечение»; смешение с Vormundschaft (опека над несовершеннолетними). Несогласованность терминов по всему разделу. | Ведение дел подопечного после прекращения попечения |
| 86501 | ru | Betreuungsgericht — суд по делам правового попечения над совершеннолетними (Vormundschaft несовершеннолетних — у Familiengericht). «Суд по делам опеки» смешивает институты; терминология раздела не единообразна. | Надзор со стороны суда по делам попечения (Betreuungsgericht) |
| 89741 | ru | Termin здесь — заседание (дата заседания) для оглашения, а не «срок» (Frist). Перевод можно понять как предельный срок. | Заседание для объявления решения |
| 86668 | ru | В алиментном праве Leistungsfähigkeit — способность предоставлять содержание без угрозы собственному содержанию; «платёжеспособность» — это Zahlungsfähigkeit (термин несостоятельности). | Способность предоставлять содержание |
| 88518 | ru | В русской правовой терминологии «убийство» — только умышленное; Fahrlässige Tötung принято передавать как «причинение смерти по неосторожности». | Причинение смерти по неосторожности |
| 86349 | ru | Калька: «исцеление» не юридический термин; речь о признании брака заключённым несмотря на порок (Heilung). | Компетенция должностного лица ЗАГС, устранение пороков заключения брака |
| 90130 | ru | vollstreckbare Urkunde — нотариальный документ с подчинением немедленному принудительному исполнению, а не любой «исполнительный документ» (Vollstreckungstitel); Schiffshypothek — ипотека судна. | Исполнимый нотариальный документ при ипотеке судна |
| 89646 | ru | versäumter Termin шире неявки: заседание считается пропущенным, если сторона до конца не вступила в разбирательство (даже присутствуя). | Вызов дела; пропущенное заседание |
| 90394 | ru | Entschädigung по § 510b ZPO — денежная компенсация вместо совершения действия, а не возмещение ущерба. | Отсутствие принудительного исполнения действий при обязанности выплатить компенсацию |
| 89660 | ru | Без уточнения непонятно, о каком восстановлении речь (Wiedereinsetzung in den vorigen Stand — восстановление пропущенного срока). | Подсудность вопроса о восстановлении пропущенного срока |
