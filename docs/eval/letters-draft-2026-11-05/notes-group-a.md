# Группа A: 8 писем (Bescheid, Mitwirkung, Jobcenter) — заметки

Проверка: JSON валиден, `letters_refs.py`: ссылок 123, нет в базе 0. Немецкие предложения ≤ 22 слов, «Коротко» — 1–2 предложения
(de и ru), Beratungshilfe только в `help` (последней), термины — из glossary.json. Все нормы читались в базе (`norm.sh`).

## Общее (для всех писем)
- **Bekanntgabe — по базе:** на четвёртый день после сдачи на почту — § 37 Abs. 2 SGB X, § 41 Abs. 2 VwVfG, § 122 Abs. 2 Nr. 1 AO
  (во всех трёх — «vierten Tag»); § 4 Abs. 2 VwZG (Einschreiben) — тоже «vierten Tag». Старое «три дня» в базе больше нигде не встретилось.
- **Конец срока в выходной:** для Widerspruchsfrist сослался на § 64 Abs. 3 SGG и § 222 Abs. 2 ZPO (через § 57 Abs. 2 VwGO), а также на
  § 26 Abs. 3 SGB X / § 31 Abs. 3 VwVfG. Какая из норм применяется к сроку возражения — вопрос толкования (в литературе спорят);
  результат один и тот же.
- **Grundsicherungsgeld:** везде по базе (§ 19 Abs. 1 SGB II), «Bürgergeld» не встречается.
- В § 31 Abs. 1, § 31a Abs. 2, § 56 SGB II в базе написано «Agentur für Arbeit», хотя речь о Jobcenter. В текстах писем — «Jobcenter»
  (это толкование: на практике решает Jobcenter, § 6d SGB II не проверял).
- Организации в `help` («Erwerbslosenberatung», «Sozialberatung», «Migrationsberatung», «Schuldnerberatung», «Mieterverein») — общие
  названия, без норм.

## 1. bescheid
- Проверил: VwVfG §§ 1 Abs. 3, 2 Abs. 2, 35, 37, 39, 41, 43, 29, 31; SGB X §§ 31, 33, 35, 36, 37, 39, 25, 26, 44; VwGO §§ 57, 58, 60, 68, 70, 74, 80;
  SGG §§ 64, 66, 67, 77, 84, 86a; AO § 122; VwZG § 3; ZPO §§ 180, 222; BGB §§ 187, 188, 193; SGB I § 36a.
- В базе только **федеральный** VwVfG; Landesbehörden (например, Ausländerbehörde) применяют закон своей земли (§ 1 Abs. 3 VwVfG).
  Написал «VwVfG oder ein Gesetz des Landes»; что законы земель почти совпадают — в тексте не утверждаю.
- **Расхождение SGB X и VwVfG:** обоснование Ermessen — в SGB X «muss», в VwVfG «soll». В тексте нейтрально «soll man auch sehen».
- «Fehlt sie oder ist sie falsch, gilt meist eine Frist von einem Jahr» — «meist», потому что в § 66 Abs. 2 SGG / § 58 Abs. 2 VwGO есть
  исключения (höhere Gewalt, разъяснение «обжалование невозможно»).
- «Eine einfache E-Mail reicht in der Regel nicht» — вывод из § 84 Abs. 1 SGG / § 70 Abs. 1 VwGO (электронная форма только с qualifizierte
  Signatur или через OZG); **толкование**, прямо в законе не сказано.
- «Notieren Sie … Heben Sie den Umschlag auf» — **совет**, в законе прямо не сказано (близкая норма — § 37 Abs. 2 SGB X).
- Zustellung: дата на конверте — только при вложении в ящик (§ 180 ZPO); при вручении в руки — день вручения. В тексте именно так.
- Wiedereinsetzung: SGG — месяц (§ 67 Abs. 2), VwGO — две недели (§ 60 Abs. 2); для Widerspruch через § 84 Abs. 2 SGG и § 70 Abs. 2 VwGO.
  Для налоговых решений (AO § 110) не проверял и не упоминал.
- «Ohne Widerspruch wird der Bescheid bindend» — § 77 SGG (только соцправо); для VwGO такой нормы в тексте нет, это общее правило
  (Bestandskraft) — **толкование** для несоциальных решений.

## 2. mitwirkung
- Проверил: SGB I §§ 16, 60, 61, 62, 65, 66, 67; SGB X §§ 19, 20, 21, 26; SGB II § 41a; SGG § 84.
- Отправитель — только ведомства по SGB (Jobcenter, Wohngeldstelle, Elterngeldstelle; WoGG и BEEG — особые части SGB, § 68 SGB I).
  **Familienkasse не указал:** Kindergeld по EStG идёт по AO, там другие нормы о содействии.
- «Der Brief ist meist noch keine Entscheidung» — **толкование** (письмо с Fristsetzung по § 66 Abs. 3 SGB I по практике не Verwaltungsakt).
- «Verlangt werden dürfen Nachweise, die für die Leistung wichtig sind» — из § 60 Abs. 1 Nr. 3 («Beweisurkunden», «erheblich») и § 65; прямо
  «только важные» в законе не сказано. Вопрос о закрашивании строк в Kontoauszüge (судебная практика BSG) **не включал**.
- «Kopien behalten, notieren» и «erklären Sie das schriftlich» — **советы**.
- § 41a Abs. 3 SGB II: последний срок для документов — «spätestens am Tag nach Bekanntgabe des Widerspruchsbescheides» — по базе.
- Восстановление выплаты после того, как вы выполнили просьбу, — «kann» (усмотрение), § 67 SGB I.

## 3. jobcenter-bewilligung
- Проверил: SGB II §§ 7 Abs. 3, 11, 11b, 19, 20, 21, 22, 28, 37, 40, 41, 41a, 42; SGB X §§ 37, 44; SGG § 84; SGB I § 60.
- Суммы Regelbedarf и Kindergeld **не указаны**: в базе их нет (Regelbedarfsstufen — по RBEG/Fortschreibungsverordnung, § 20 Abs. 1a).
  В образце — «Betrag siehe Berechnungsbogen».
- Karenzzeit в § 22 Abs. 1 по базе: год только для **Unterkunft**, не для отопления; исключения: выше чем в 1,5 раза, предел за м²,
  Mietpreisbremse. В образце — «mit Ausnahmen».
- «Für die Zeit danach brauchen Sie einen neuen Antrag» — вывод из § 37 Abs. 1 и § 41 Abs. 3; слово «Weiterbewilligungsantrag» в законе нет.
- Überprüfungsantrag: «nur für kurze Zeit nachgezahlt» — по § 40 Abs. 1 Satz 2 Nr. 2 SGB II год вместо четырёх (§ 44 Abs. 4 SGB X, отсчёт от
  начала года заявления). Сознательно без точной формулы.
- § 41 Abs. 3: в законе «soll insbesondere … regelmäßig auf sechs Monate verkürzt werden» — в тексте «soll».

## 4. jobcenter-aenderung
- Проверил: SGB X §§ 24, 33, 39, 48, 50; SGB II §§ 11b, 39, 40, 41a; SGG §§ 84, 86, 86b; SGB I § 60.
- **Толкование:** уменьшение выплаты Änderungsbescheid = частичная Aufhebung, поэтому § 39 Nr. 1 SGB II (нет aufschiebende Wirkung).
- «Legen Sie beide Bescheide nebeneinander», «Vergleichen Sie …» — **советы**.
- Rückwirkung по § 48 Abs. 1 Satz 2: перечислил Nr. 3 (доход) и Nr. 2 («vorsätzlich oder grob fahrlässig» не сообщили); Nr. 4 не упоминал.
- § 96 SGG (новое решение во время иска) не включал, только § 86 SGG (во время Widerspruch).

## 5. jobcenter-aufhebung-erstattung
- Проверил: SGB X §§ 24, 33, 41, 45, 48, 50; SGB II §§ 11b, 39, 40, 43, 44; SGG §§ 84, 86a, 86b; SGB IV § 76.
- **Главное сомнение — aufschiebende Wirkung.** § 39 Nr. 1 SGB II по базе: нет aufschiebende Wirkung против VA, который «aufhebt,
  zurücknimmt, widerruft, entzieht …». Erstattung (§ 50 SGB X) там **не названа**, поэтому для неё — общее правило § 86a Abs. 1 SGG
  (возражение приостанавливает). Это **толкование** (так считает большинство LSG); юристу проверить.
- Порог 50 евро (§ 40 Abs. 1 Satz 3 SGB II) — для всей Bedarfsgemeinschaft, только для отмены за прошлое — по базе.
- Aufrechnung 10 % / 30 % (§ 43 Abs. 2 SGB II): 10 % — при Erstattung из-за § 41a или § 48 Abs. 1 Satz 2 Nr. 3 (доход), иначе 30 %; вместе
  не больше 30 %. В образце причина — доход, значит 10 %.
- «Auf Ihr Verschulden kommt es dabei nicht an» (при Nr. 3) — из текста нормы (в Nr. 3 нет условия о вине), но формулировка — **толкование**.
- Срок «год с момента, когда узнал факты» — § 45 Abs. 4 Satz 2, через § 48 Abs. 4 (кроме Nr. 1). Сроки два/десять лет § 45 Abs. 3 не включал (сложно).
- «Ratenzahlung» (рассрочка): в SGB II нормы о Stundung нет, только Erlass (§ 44 SGB II). § 76 SGB IV — для Versicherungsträger, для Jobcenter не
  проверял. Поэтому «Fragen Sie auch nach Ratenzahlung» — **совет**, ссылка только на § 44 SGB II. Термин «Stundung» в `terms` не ставил.
- Fehlende Anhörung: написано «Musste das Jobcenter Sie anhören …» — потому что есть исключения § 24 Abs. 2 SGB X (Nr. 5 —
  einkommensabhängige Leistungen); применимы ли они к отмене за прошлое — **спорно**, не утверждаю.

## 6. jobcenter-leistungsminderung
- Проверил: SGB II §§ 31, 31a, 31b, 32, 39; SGB X § 33; SGG §§ 84, 86b.
- По базе (новая редакция): минус **30 %** Regelbedarf, срок **3 месяца** (§ 31b Abs. 2); Meldeversäumnis — 30 %, **1 месяц** (§ 32);
  в сумме не больше 30 % (§ 31a Abs. 4); KdU не урезаются; при отказе от работы, которую можно начать сразу, — Regelbedarf снимается
  полностью (§ 31a Abs. 7), снимают через месяц, если работа больше невозможна, не позже двух месяцев (§ 31b Abs. 3).
- Если из-за снижения выплаты не остаётся, дают 1 евро (§ 31a Abs. 4 Satz 3) — **не включал** (непонятно для читателя без объяснения,
  зачем это нужно; причина — страховка — в законе не сказана).
- Отмена снижения после выполнения обязанности — «frühestens nach einem Monat» — из § 31b Abs. 2 Satz 2 (снижение должно было длиться не меньше месяца).
- В образце Maßnahme «Bewerbungstraining» — выдуманный пример.

## 7. jobcenter-kostensenkung
- Проверил: SGB II § 22 Abs. 1, 1a, 4, 6, 10; BGB § 556d.
- **База говорит иначе, чем задание:** Karenzzeit — **один год** (не шесть месяцев). Шесть месяцев — это срок, в течение которого
  после Karenzzeit (и для отопления — сразу) ещё платят полные расходы («in der Regel jedoch längstens für sechs Monate», Satz 9);
  Karenzzeit в эти шесть месяцев не засчитывается (Satz 10). Написано по базе.
- Новое в базе: Abs. 1a — Jobcenter **сообщает** о превышении и объясняет срок и условия; Mietpreisbremse (Satz 8 Nr. 2) — Jobcenter
  **должен** предложить заявить претензию (rügen) арендодателю; при смерти члена семьи — не меньше 12 месяцев; превышение в 1,5 раза —
  не оплачивается и в Karenzzeit.
- **Толкование:** «Die Aufforderung ist meist noch kein Bescheid» — в тексте письма не утверждаю прямо (убрал из recognize), но в образце
  она показана как «Mitteilung». По практике BSG это не Verwaltungsakt, решение о сумме — в следующем Bescheid. Юристу.
- Откуда считать шесть месяцев — в законе прямо не сказано («Das Datum steht im Brief»); по практике — с момента Kostensenkungsaufforderung.
- Причины против переезда (болезнь, уход, школа детей) — **примеры из практики**, в законе только «nicht möglich oder nicht zuzumuten».
- «Sammeln Sie Nachweise» — **совет**.
- Обязано ли Jobcenter назвать в письме конкретную уместную сумму — в § 22 Abs. 1a прямо не сказано; в тексте этого не утверждаю.

## 8. jobcenter-weiterbewilligung
- Проверил: SGB II §§ 12 Abs. 3, 37, 41, 41a; SGB I §§ 16, 60; SGG § 84.
- Слова «Weiterbewilligungsantrag» в SGB II нет; по закону это просто новый Antrag (§ 37 Abs. 1). Обязанности Jobcenter напоминать в базе
  не нашёл — «Erinnerung» — практика.
- § 37 Abs. 2: заявление действует с 1-го числа месяца подачи — по базе. Пример: конец срока 31 марта, заявление 20 мая — апрель
  пропадает (заявление действует с 1 мая). Дата «bis zum 1. März» в образце — **не законный срок** (так и написано).
- В § 37 Abs. 2 в базе ещё есть правило про Heizkosten (Satz 3–4) — только для заявлений до 31.12.2023, не включал.
- «Stellen Sie den Antrag rechtzeitig, auch wenn noch Unterlagen fehlen. Fehlende Nachweise können Sie nachreichen» и «Kopie und
  Eingangsstempel» — **советы**.
- § 16 Abs. 2 SGB I: заявление в другом ведомстве или Gemeinde считается поданным в день поступления туда — по базе.
- Vermögen оценивается на момент нового заявления (§ 12 Abs. 3 SGB II: «erneute Bewilligung») — по базе.
