# Группа C — Familienkasse и Finanzamt (7 писем), заметки

Проверено 05.11.2026 по локальной базе (`norm.sh`, действующие редакции). `letters_refs.py`: ссылок 97, нет в базе 0.
Проверка как в `LetterCatalogTests`: немецкие предложения ≤ 22 слов, «Коротко» — 1–2 предложения, Beratungshilfe только последней в `help`,
термины — из glossary.json. Всё проходит.

## Общее (для всех семи писем)

- **Bekanntgabe (§ 122 Abs. 2 AO) — сверено дословно:** «bei einer Übermittlung im Inland am **vierten** Tage nach der Aufgabe zur Post»,
  за границу — «einen Monat nach der Aufgabe zur Post»; «außer wenn er nicht oder zu einem späteren Zeitpunkt zugegangen ist; im Zweifel hat die
  Behörde den Zugang … nachzuweisen». Электронно отправленный — тоже на 4-й день (§ 122 Abs. 2a); выставленный для скачивания (ELSTER) —
  на 4-й день после размещения (§ 122a Abs. 4). В базе уже **четвёртый** день (раньше был третий — изменение Postrechtsmodernisierungsgesetz).
- **Не написал:** сдвигается ли сам день Bekanntgabe, если 4-й день — выходной. В § 122 об этом ничего нет; написал только, что сдвигается
  **конец срока** (§ 108 Abs. 3 AO). Практика BFH (сдвиг и дня Bekanntgabe) — вопрос юристу.
- Familienkasse — Finanzbehörde (§ 6 Abs. 2 Nr. 6 AO), Kindergeld — Steuervergütung (§ 31 Satz 3 EStG), поэтому везде AO: Einspruch
  (§§ 347, 355), а не Widerspruch. Возврат — § 37 Abs. 2 AO.
- Пример расчёта срока (письмо 4): 3 марта сдано на почту → 7 марта Bekanntgabe → конец месячного срока 7 апреля (§ 108 Abs. 1 AO,
  §§ 187 Abs. 1, 188 Abs. 2 BGB). Предполагается, что дата в Bescheid = день сдачи на почту; в образце написал «zur Post gegeben am», чтобы не
  утверждать это.
- `help`: «Lohnsteuerhilfeverein» — по § 4 Abs. 4 Nr. 3 StBerG (редакция в базе) Lohnsteuerhilfevereine вправе помогать членам
  «beim Familienleistungsausgleich» (= Kindergeld), если у них доходы по § 4 Abs. 1 (наёмный труд и т. п.). «Migrationsberatung»,
  «Schuldnerberatung», «Steuerberater» — без нормы, как в образцах. Beratungshilfe и в налоговых делах возможна (§ 2 Abs. 2 BerHG «in allen
  rechtlichen Angelegenheiten»).
- Мнений и оценок нет; шаблонов Einspruch нет.

## 1. familienkasse-kindergeld-bescheid

- Проверено: EStG §§ 31, 32 Abs. 3–4, 62 Abs. 2, 63 Abs. 1, 64 Abs. 1, 66 Abs. 1–2, 68 Abs. 1, 70 Abs. 1; AO §§ 6 Abs. 2, 108, 110, 122,
  347, 355, 356, 357.
- **Сумма 259 € (§ 66 Abs. 1 EStG в базе).** Образец перенесён целиком в 2026 год (с января 2026, заявление в июле 2026 → доплата январь–июнь),
  чтобы не смешивать с прежними суммами (в 2025 было 255 €, этой редакции в базе как действующей нет).
- 6 месяцев задним числом — § 70 Abs. 1 Satz 2 EStG дословно («für die letzten sechs Monate vor Beginn des Monats, in dem der Antrag … eingegangen
  ist»). Право на пособие при этом сохраняется (Satz 3) — не писал, чтобы не путать.
- «Bis zum Monat des 18. Geburtstags zählt jedes Kind» — упрощение § 32 Abs. 3 («in jedem folgenden Kalendermonat, zu dessen Beginn es das
  18. Lebensjahr noch nicht vollendet hat»). Для родившихся 1-го числа месяца последним месяцем будет предыдущий — тонкость не указана.
- «Ausländer ohne Freizügigkeit … nur mit bestimmten Aufenthaltstiteln» — § 62 Abs. 2 EStG; список длинный, дан один пример (Niederlassungserlaubnis).
- «Stellen Sie den Antrag deshalb früh» — совет, вытекает из § 70 Abs. 1 Satz 2.

## 2. familienkasse-nachweise

- Проверено: AO §§ 37 Abs. 2, 88 Abs. 1, 89 Abs. 1, 90 Abs. 1, 93 Abs. 1, 97 Abs. 1, 109 Abs. 1, 347, 355; EStG §§ 32 Abs. 4, 63 Abs. 1, 68 Abs. 1, 70 Abs. 2.
- **Толкование:** «нет документов → назначение могут отменить и потребовать деньги назад». В законе прямо так не сказано: есть обязанность
  участвовать (§ 90 AO, § 68 EStG), отмена при отпадении условий (§ 70 Abs. 2 EStG) и возврат (§ 37 Abs. 2 AO). То, что недоказанные условия
  идут во вред получателю, — практика (Feststellungslast), не текст нормы. В образце это сказано словами ведомства («kann … aufgehoben werden»).
- «Nach einer ersten Ausbildung … bis 20 Wochenstunden oder ein Minijob schaden nicht» — § 32 Abs. 4 Satz 2–3 EStG (упрощено:
  Ausbildungsdienstverhältnis не упомянуто).
- «Behalten Sie Kopien, notieren Sie das Datum» — совет, в законе прямо не сказано (ссылки §§ 90, 97 AO — ближайшие).
- Zwangsgeld за непредставление документов (§ 328 AO теоретически возможен) — сознательно не упомянут: на практике Familienkasse так не делает,
  а в законе для Kindergeld особого правила нет. Вопрос юристу, нужно ли.

## 3. familienkasse-aufhebung-rueckforderung

- Проверено: EStG §§ 31, 32 Abs. 4, 66, 70 Abs. 2–3, 75 Abs. 1; AO §§ 37 Abs. 2, 91 Abs. 1, 122, 220 Abs. 2, 222, 227, 234, 238 Abs. 1,
  240 Abs. 1, 347, 355, 357, 361.
- **Stundung (§ 222 AO) — сверено:** «ganz oder teilweise stunden, wenn die Einziehung bei Fälligkeit eine erhebliche Härte … und der Anspruch durch
  die Stundung nicht gefährdet erscheint»; «in der Regel nur auf Antrag und gegen Sicherheitsleistung». Условие «не под угрозой» и «обычно под
  залог» в тексте письма **не упомянуты** (ради простоты) — при желании добавить. Слово «рассрочка» (Ratenzahlung) в законе нет; это частичная
  Stundung на практике — поэтому написал «ganz oder für einen Teil», без слова «Raten».
- Stundungszinsen 0,5 % за полный месяц — § 234 Abs. 1, § 238 Abs. 1 AO; отказ от процентов — § 234 Abs. 2.
- Säumniszuschlag на возврат пособия — § 240 Abs. 1 Satz 2 AO («zurückzuzahlende Steuervergütungen») + § 31 Satz 3 EStG (Kindergeld — Steuervergütung).
  Это толкование связки двух норм, но оно общепринятое.
- Удержание из текущего пособия до половины — § 75 Abs. 1 EStG дословно (если не докажете, что станете hilfebedürftig по SGB II/XII).
- § 70 Abs. 3 EStG (ошибка самой Familienkasse исправляется только на будущее) — **не включил**: без разбора случая (§§ 172 ff. AO) легко
  ввести в заблуждение. Возможная тема для юриста.
- Сбор долга на практике ведёт Inkasso-Service BA — в законе базы нет, не упомянуто.
- Сумма 1 554 € = 6 × 259 € (январь–июнь 2026).

## 4. finanzamt-steuerbescheid

- Проверено: AO §§ 108, 121, 122, 122a, 129, 155, 157, 164, 172 Abs. 1, 173 Abs. 1, 355, 356, 357, 361, 362, 367 Abs. 2; EStG §§ 25 Abs. 1,
  36 Abs. 2 и 4; FGO §§ 44, 47; BGB §§ 187, 188.
- Срок оплаты: § 36 Abs. 4 EStG — Abschlusszahlung «innerhalb eines Monats nach Bekanntgabe», а неуплаченные наступившие Vorauszahlungen —
  «sofort». В «Коротко» поэтому «meist».
- «ELSTER» — название из практики; в законе — «Nutzerkonto» (§ 122a Abs. 1 AO), уведомление в день размещения (§ 122a Abs. 1 Satz 3).
- «Danach geht eine Änderung zu Ihren Gunsten nur noch in Ausnahmefällen» — обобщение § 172 Abs. 1 Nr. 2 a (заявление до конца срока Einspruch)
  и § 173 Abs. 1 Nr. 2 (новые факты без грубой вины); исключения перечислены не все (§§ 164, 165, 175 …).
- Verböserung (§ 367 Abs. 2 AO) — только с предупреждением; отзыв Einspruch до решения — § 362 Abs. 1.
- Пример «Erläuterungen» (ноутбук наполовину) — выдумка для образца; налоговое правило за ним не утверждается (note ссылается только на § 121 AO).
- Begründung Einspruch по § 357 Abs. 3 AO — «soll», не обязательна; про возможный Ausschlussfrist (§ 364b AO) не писал.

## 5. finanzamt-abgabeaufforderung

- Проверено: AO §§ 89, 109, 149 Abs. 1–3, 152 Abs. 1 и 5, 162 Abs. 1–2, 328, 329, 332, 333, 335, 347, 355; EStG §§ 25 Abs. 3–4, 36, 46 Abs. 2.
- **Срок 7 месяцев (31 июля) — по базе** (§ 149 Abs. 2 AO). Переходные продлённые сроки прошлых лет (EGAO, 2020–2023) в базе не отражены
  как действующие — образец взят за 2024 год (срок 31.07.2025), где переходного правила уже нет.
- «Das gilt auch, wenn Sie sonst keine abgeben müssten» — толкование § 149 Abs. 1 Satz 2 AO («Zur Abgabe … ist auch verpflichtet, wer hierzu von der
  Finanzbehörde aufgefordert wird»).
- Обязанность подать (§ 46 Abs. 2 EStG) — упрощено: «Steuerklasse V» (в законе: супруги, оба с зарплатой, один в классе V или VI, либо фактор
  в IV, Nr. 3a), «zwei Arbeitgeber gleichzeitig» (Nr. 2), «mehr als 410 Euro Lohnersatz» (Nr. 1 — доходы под Progressionsvorbehalt, например
  Arbeitslosengeld, Elterngeld).
- «Haben Sie nur Arbeitslohn, dürfen Sie auch auf Papier abgeben» — § 25 Abs. 4 EStG: электронно обязательно только при доходах § 2 Abs. 1 Nr. 1–3
  (сельское хозяйство, промысел, самостоятельная деятельность). Подпись — § 25 Abs. 3.
- Zwangsgeld: письменное предупреждение, срок, точная сумма (§ 332), максимум 25 000 € (§ 329), назначение после пропуска срока (§ 333),
  прекращение взыскания после исполнения (§ 335 «ist der Vollzug einzustellen»). Вернут ли уже уплаченный Zwangsgeld — в законе не сказано, не писал.
- § 152 Abs. 5 Satz 3 AO (первое требование после законного срока → просрочка с даты в письме) — дословно по базе.
- Сумма Zwangsgeld 300 € в образце — выдумка.

## 6. finanzamt-verspaetungszuschlag

- Проверено: AO §§ 3 Abs. 4, 109, 122, 122a, 149 Abs. 2, 152 Abs. 1–3, 5, 10–12, 220 Abs. 2, 222, 227, 240 Abs. 2, 254 Abs. 1, 347, 355; EStG § 46 Abs. 2.
- **Толкование:** «за добровольную декларацию надбавки нет» — из § 152 Abs. 1 («wer seiner Verpflichtung zur Abgabe … nicht … nachkommt»)
  и § 46 Abs. 2 Nr. 8 EStG (Antragsveranlagung). Прямо так в законе не написано.
- Обязательная надбавка после 14 месяцев (§ 152 Abs. 2 Nr. 1) и исключения (§ 152 Abs. 3 Nr. 1–3): продление срока, налог 0 или отрицательный,
  налог не больше авансов + удержанного («keine Nachzahlung» — упрощение Nr. 3).
- «Im Ermessensfall muss das Finanzamt dann verzichten» — § 152 Abs. 1 Satz 2 («ist abzusehen»), действует для случаев Abs. 1; при Abs. 2 —
  «abweichend von Absatz 1 ist festzusetzen». Что извинение после 14 месяцев не помогает (кроме задним числом продлённого срока, § 109 Abs. 1
  Satz 2) — толкование, в письме сказано только через «Pflicht» и исключения.
- Пример: срок 31.07.2025, поступило 15.01.2026 → 6 начатых месяцев (авг.–янв.) × 25 € = 150 € (минимум § 152 Abs. 5 Satz 2).
  Это случай до 14 месяцев, то есть по усмотрению.
- «Attest» как пример уважительной причины — совет, в законе только «glaubhaft macht».
- Пени на надбавку не начисляются — § 240 Abs. 2 AO + § 3 Abs. 4 Nr. 2 AO (надбавка — steuerliche Nebenleistung).

## 7. finanzamt-saeumnis-mahnung

- Проверено: AO §§ 218 Abs. 1–2, 222, 224 Abs. 2, 227, 240 Abs. 1–3, 249 Abs. 1, 254 Abs. 1, 258, 259, 309 Abs. 1 и 3, 337 Abs. 1–2;
  EStG § 36 Abs. 4; ZPO §§ 850k Abs. 1, 899 Abs. 1.
- Расчёт образца: срок 12.08.2025, долг 1 230 € → округление до 1 200 € → 12 € в месяц; к 5 октября начато 2 месяца (13.08–12.09, 13.09–12.10) → 24 €.
- Schonfrist 3 дня не действует при оплате наличными/чеком (§ 240 Abs. 3 Satz 2 + § 224 Abs. 2 Nr. 1) — поэтому в тексте «bei Überweisung».
- Mahnung сама — не Verwaltungsakt; Einspruch против неё не упомянут (это толкование, поэтому не включено). Спор о пенях — через
  Abrechnungsbescheid (§ 218 Abs. 2 AO) — дословно по базе.
- Erlass пеней (§ 227 AO): на практике при неплатёжеспособности списывают половину (практика BFH/AEAO) — в законе нет, не писал.
- **Сомнение:** Pfändungsschutzkonto (§§ 850k, 899 ZPO) при аресте счёта Finanzamt. В § 309 Abs. 3 AO названы только §§ 833a и 907 ZPO;
  защита P-Konto работает как свойство счёта в банке («Wird Guthaben auf dem Pfändungsschutzkonto … gepfändet»), и на практике действует и при
  взыскании по AO. Прямой отсылки AO к § 899 ZPO в базе нет — отметить юристу.
- Vermögensauskunft (§ 284 AO) не включена, чтобы не перегружать; можно добавить отдельной строкой.

## Главные сомнения (кратко)

1. Сдвиг дня Bekanntgabe на рабочий день, если 4-й день — выходной (в тексте только сдвиг конца срока, § 108 Abs. 3 AO).
2. «Нет документов → отмена» в письме 2 — практика (Feststellungslast), не прямой текст.
3. P-Konto при аресте счёта Finanzamt — нет прямой отсылки в AO.
4. Упрощения § 46 Abs. 2 EStG (кто обязан подавать) и § 172/173 AO (изменение после срока).
5. Stundung — не упомянуты условия «не под угрозой» и «обычно под залог» (§ 222 Satz 2 AO).
