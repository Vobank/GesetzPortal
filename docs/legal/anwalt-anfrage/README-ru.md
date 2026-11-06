# Запрос адвокату — что сделать (для владельца)

Папка собрана Claude Code ночью 06.11.2026. Отправляете вы; программа никому не пишет.

## Шаг 1. Выбрать адресатов
Откройте `kandidaten.md`. Мой выбор для начала — 2–3 канцелярии сразу (ITMR, KARIMI.legal, HÄRTING), чтобы сравнить
фиксированные цены. Перед письмом проверьте титул «Fachanwalt» в официальном справочнике адвокатов (BRAK).

## Шаг 2. Прикрепить один файл
**`kurzbeschreibung.pdf`** (2 страницы, на немецком, проверен глазами 06.11.2026: умлауты на месте, русского текста нет):
что за сайт и для кого, этапы A/B/C, какие данные, где ИИ и что выключено, чего сайт не делает. Это тот же текст, что
`kurzbeschreibung.md`; если описание поменяется — PDF пересобирает Claude Code (`tools/md2html.py` → Chrome «Печать в PDF»).

По вашему письму подробный список вопросов (`../Rechtsfragen-GesetzPortal.md`) и черновики Impressum и
Datenschutzerklärung **не прикладываются** — отправляются, если адвокат попросит («Eine ausführliche Fragenliste sende ich
Ihnen gern zu»).

## Шаг 3. Текст письма
Тема: **«Anfrage: rechtliche Prüfung eines Informationsportals zum deutschen Recht (RDG, DSGVO) – Festpreis?»**

**Текст — владельца, дословно** (файл `docs/legal/Briefe-2026-11-06.md`, 06.11.2026). Каждому адвокату — отдельным
письмом; если имя известно — «Sehr geehrte Frau …» / «Sehr geehrter Herr …». Вложение — Kurzbeschreibung (PDF).

> Sehr geehrte Damen und Herren,
>
> ich baue als Privatperson ein mehrsprachiges Online-Portal zum deutschen Bundesrecht auf (Arbeitstitel „GesetzPortal“). Es richtet sich vor allem an Menschen, die Deutsch nicht als Muttersprache sprechen. Eine Kurzbeschreibung (zwei Seiten) habe ich angehängt.
>
> Der Start ist in drei Stufen geplant:
>
> Stufe A – kostenloses Nachschlagewerk: Gesetzestexte von gesetze-im-internet.de im Originalwortlaut, Suche, Glossar, maschinell übersetzte Überschriften, einfache Themenseiten. Keine Tracker.
> Stufe B – KI-gestützte Antworten auf konkrete Fragen der Nutzer mit Angabe der einschlägigen Vorschriften (Sprachmodell eines US-Anbieters).
> Stufe C – kostenpflichtige Antwortpakete.
>
> Stufe B und C sollen erst nach anwaltlicher Prüfung starten. Für Stufe A geht es vor allem um: Impressum, Datenschutzerklärung, Cookies (§ 25 TDDDG), Haftungshinweise, die Abgrenzung der Themenseiten zur Rechtsdienstleistung (RDG) und die Kennzeichnung der maschinellen Übersetzung (KI-Verordnung).
>
> Übernehmen Sie solche Mandate? Falls ja, würde ich gern zunächst nur Stufe A beauftragen – mit schriftlicher Stellungnahme (konkrete Hinweise und Empfehlungen) und einer kurzen Nachprüfung nach Umsetzung. Zu welchem Festpreis inklusive Umsatzsteuer wäre das möglich?
>
> Für Stufe B und C würde ich Sie später gern ebenfalls beauftragen. Eine grobe Einschätzung des Aufwands wäre hilfreich, ist für die Antwort aber nicht nötig. Eine ausführliche Fragenliste sende ich Ihnen gern zu.
>
> Mit freundlichen Grüßen
> [Vorname Nachname]
> [E-Mail-Adresse, Telefon]

## Шаг 4. Сравнить ответы
Что сравнить: фиксированная цена за этап A, срок, письменное заключение или только разговор, входит ли проверка
Impressum и Datenschutzerklärung. Ответы можно положить в эту папку — я сведу их в таблицу.
