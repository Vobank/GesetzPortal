# GesetzPortal – Sachstand und Fragen für die rechtliche Prüfung

Stand: 3. November 2026 (abends ergänzt). Erstellt von Claude Code (KI-Assistent des Betreibers) auf Grundlage des
Quellcodes und der Projektdokumentation. **Dieses Dokument enthält nur Tatsachen über die Website und Fragen – keine
rechtlichen Bewertungen.** Arbeitstitel der Website: „GesetzPortal“ (Name und Domain noch offen).

> **Bitte an Sie:** Die Fragen in Abschnitt 6 sind in zwei Stufen geteilt. **Bitte prüfen Sie zuerst Stufe A** – sie
> wird für den Start des kostenlosen Teils gebraucht (Gesetze lesen, Suche, Glossar). **Stufe B** betrifft die
> kostenpflichtige Auskunft; sie ist ausgeschaltet und kann warten.

## 1. Stand des Projekts

- Die Website läuft derzeit **nur lokal beim Betreiber** (Entwicklung). Sie ist noch nicht öffentlich erreichbar.
  Hosting-Anbieter ist noch nicht gewählt (Kandidaten: Hetzner, OVH, netcup – Rechenzentren in der EU).
- Inhalt: das Bundesrecht der Bundesrepublik Deutschland (6 143 Gesetze und Verordnungen) aus der amtlichen Quelle
  **gesetze-im-internet.de**, täglich abgeglichen. Gesetzestexte werden **nur auf Deutsch** angezeigt.
- Zielgruppe: Menschen in Deutschland und weltweit, auch ohne Deutsch- und Rechtskenntnisse. Oberfläche in 12 Sprachen
  vorbereitet; im Produktivbetrieb sichtbar sind zunächst **Deutsch und Russisch**.
- Der Betreiber ist eine Privatperson (kein Rechtsanwalt). Ein Rechtsanwalt ist noch nicht eingebunden.

## 2. Was kostenlos ist und was kostenpflichtig werden soll

| Funktion | Heute | Geplant |
|---|---|---|
| Gesetze lesen (Liste aller Gesetze, Inhaltsübersicht, einzelne Vorschrift) | kostenlos, ohne Registrierung | unverändert |
| Suche: Frage in eigenen Worten (jede Sprache) → passende Vorschriften | kostenlos, ohne Registrierung | unverändert |
| Glossar deutscher Rechtsbegriffe mit Übersetzungen | kostenlos | unverändert |
| **„Auskunft“**: automatisch erstellte Antwort auf eine Frage mit Verweisen auf Vorschriften | im Produktivmodus **ausgeschaltet**; in der Entwicklung mit lokalem Modell | **kostenpflichtig in Paketen** (z. B. Paket mit mehreren Antworten); Preis und Modell (Stripe oder Merchant of Record) noch offen; ggf. kleines Freikontingent nach E-Mail-Anmeldung |

Auf der Seite steht über dem Knopf „Antwort erhalten“ derzeit der Platzhalter **„Preis: PLATZHALTER – Preis noch nicht
festgelegt“**. Konto, Bezahlung und Anmeldung gibt es noch nicht.

## 3. Wie die Auskunft funktioniert

1. Der Nutzer schreibt eine Frage in eigenen Worten. Zuerst zeigt die Website **kostenlos** die gefundenen Vorschriften
   (Suche über alle Gesetze).
2. Unter den ersten Vorschriften steht der Block „Antwort auf Ihre Frage“ mit Erklärung, Preis und Knopf „Antwort
   erhalten“. **Die Auskunft startet nur durch Klick auf diesen Knopf** – nicht beim Öffnen der Seite und nicht durch die
   Eingabetaste im Suchfeld.
3. Ein Sprachmodell erhält **die Frage und den Wortlaut der gefundenen Vorschriften** aus 22 Kerngesetzen (u. a. BGB,
   StGB, SGB II, SGB XII, AufenthG, AsylG, KSchG, EStG, VwGO, OWiG). Es soll **nur auf Grundlage dieser Vorschriften**
   antworten und zu jeder Aussage die Vorschrift nennen.
4. **Ein Programm prüft jeden Verweis** in der Antwort gegen die Datenbank. Nennt das Modell eine Vorschrift, die es
   nicht gibt, wird **die Antwort nicht angezeigt** (stattdessen: „Die Auskunft konnte nicht zuverlässig erstellt werden“
   und die gefundenen Vorschriften).
5. Gibt es in den Vorschriften keine Grundlage, sagt die Website das ehrlich („In den Gesetzen, mit denen die Auskunft
   arbeitet, findet sich dazu keine Antwort“) und zeigt Hinweise auf Vorschriften anderer Gesetze und Hilfestellen.
   Fragen außerhalb des deutschen Bundesrechts werden abgelehnt.
6. Die Antwort ist wie eine Auskunft aufgebaut: „So habe ich Ihre Frage verstanden“, Ergebnis, ggf. Frist,
   Begründung, Vorschriften (zum Nachlesen, Links öffnen sich in neuem Tab), „Wo Sie Hilfe bekommen“, KI-Hinweis.
7. Begrenzung: höchstens 5 Fragen je IP-Adresse in 10 Minuten.
8. **Modell:** in der Entwicklung ein lokales offenes Modell (gemma, auf dem Rechner des Betreibers). Für den Betrieb
   vorläufig vorgesehen: **Claude Opus 5.5 über die Anthropic-API** – endgültige Entscheidung offen. Vertragspartner
   für Kunden im EWR laut Commercial Terms: Anthropic Ireland, Limited (Abschnitt 5.4). Das Umschreiben der Suchanfrage
   über Anthropic ist **im Betrieb ausgeschaltet**, bis Sie die Fragen zur Übermittlung in die USA beantwortet haben
   (Abschnitt 5.1).
9. Ziel des Betreibers für die Qualität: Niveau einer Juristin / eines Juristen in Deutschland. Die Positionierung
   ist bisher „Rechtsinformation, keine Rechtsberatung“.

## 4. Hinweise und Disclaimer auf der Website (Wortlaut)

| Wo | Deutsch | Russisch |
|---|---|---|
| Fußzeile jeder Seite | Rechtsinformation, keine Rechtsberatung. Verbindlich ist allein der amtliche Wortlaut. | Правовая информация, а не юридическая консультация. Юридическую силу имеет только официальный немецкий текст. |
| Fußzeile | Quelle der Gesetzestexte: gesetze-im-internet.de · Stand der Texte: ‹Datum› | (entsprechend) |
| Startseite, „Warum Sie uns vertrauen können“ | Die Texte stammen aus der amtlichen Quelle gesetze-im-internet.de (Stand: ‹Datum›). · Genaue Verweise auf den amtlichen Text: Jeden Verweis auf eine Vorschrift prüft ein Programm. · Das ist Rechtsinformation, keine Rechtsberatung durch eine Anwältin oder einen Anwalt. | (entsprechend) |
| Über dem Knopf „Antwort erhalten“ | Die Auswertung wird automatisch mit Hilfe von KI anhand der Texte dieser Vorschriften erstellt. Sie ist keine anwaltliche Beratung. – Preis: PLATZHALTER | Разбор составляется автоматически, с помощью ИИ, по текстам этих норм. Это не консультация адвоката. |
| Unter jeder Auskunft | Diese Auskunft wurde automatisch mit einem KI-Sprachmodell erstellt – ausschließlich auf Grundlage der angezeigten Vorschriften. Sie ist Rechtsinformation, keine Rechtsberatung, und kann Fehler enthalten. Verbindlich ist allein der amtliche Wortlaut. | Этот ответ создан автоматически языковой моделью ИИ — только на основе показанных норм. … |
| Seite der Auskunft | Die Auskunft stützt sich ausschließlich auf die Kerngesetze (z. B. BGB, StGB, SGB II, AufenthG) und nennt zu jeder Aussage die Vorschrift. | (entsprechend) |
| Seiten mit Gesetzestext (nicht-deutsche Oberfläche) | (ru) Текст закона приведён на языке оригинала — немецком. | |
| Übersetzte Überschriften | Übersetzungen der Überschriften sind automatisch und nicht geprüft. Maßgeblich ist der deutsche Text. | Переводы заголовков — автоматические, не проверены. … |
| Glossar | Übersetzungen und Erläuterungen sind Entwürfe und noch nicht von Juristen und Muttersprachlern geprüft. Maßgeblich ist der deutsche Gesetzestext. | (entsprechend) |
| „Wo Sie Hilfe bekommen“ | Nennt Mietervereine, Verbraucherzentralen, Gewerkschaften, Sozialverbände (VdK, SoVD), Migrationsberatung, Lohnsteuerhilfevereine, Rechtsanwälte und Beratungshilfe beim Amtsgericht – je nach Rechtsgebiet. | |

Bildschirmfotos (Russisch, hell): Startseite `../design/2026-11-02-home/`, Suchergebnisse mit Knopf und
Preis-Platzhalter `../design/2026-11-03-search/5-ru-search-first5-phone.png` und `6-…-desktop.png`, Auskunft
`../design/2026-11-03-frage/2-ru-answer-desktop.png`, Absage mit Hinweisen `../design/2026-11-03-frage/3-ru-no-basis-hints-desktop.png`,
Vorschrift `../design/2026-11-03-reading/8-ru-573-desktop.png`. Neue Fotos dieses Stands: `../design/2026-11-03-afternoon/`.

## 5. Welche Daten die Website verarbeitet und wohin sie gehen

Stand des Quellcodes. Hosting und Server-Protokolle des künftigen Anbieters sind noch nicht festgelegt.

### 5.1 Suche (kostenlos)
- Die Frage wird per **GET in der Adresse** übertragen (`/ru/suche?q=…`). Sie steht damit im Browserverlauf des Nutzers.
- **Protokolle (Stand 03.11.2026, geprüft):** Die Anwendung schreibt weder Adressen der Aufrufe noch den Suchtext in ihr
  Protokoll (Protokollstufe für Anfragen: nur Warnungen). Geprüft im Produktivmodus auf dem Rechner des Betreibers: Suche
  mit einem Kennwort in der Adresse und im Referer – das Kennwort stand danach in keinem Protokoll der Anwendung.
- **Referer:** Jede Seite sendet `Referrer-Policy: strict-origin`. Beim Klick von den Suchergebnissen auf eine Vorschrift
  übermittelt der Browser dadurch nur die Adresse der Website, nicht die Suchfrage – auch nicht an den eigenen Server.
- **Server-Protokolle des künftigen Hosters/Webservers** (noch kein Server): geplant ist ein Webserver ohne
  Zugriffsprotokoll oder mit einem Filter, der den Parameter `q` und den Referer entfernt; Datenbank ohne
  Anfrageprotokoll. Nach der Einrichtung soll dieselbe Prüfung mit einem Kennwort wiederholt werden.
- Für die Suche nach Bedeutung wird die Frage auf dem **eigenen Server** in Zahlen umgerechnet (Modell bge-m3, lokal) –
  ohne Übermittlung an Dritte.
- **Umschreiben der Frage** in deutsche Rechtsbegriffe durch ein Sprachmodell: in der Entwicklung lokal (gemma, auf dem
  Rechner des Betreibers). **Im Betrieb ausgeschaltet** (Einstellung `QueryRewrite:Provider = Off`): Über Anthropic
  (USA) würde **jeder Suchtext** dorthin gehen – das soll erst nach Ihrer Antwort eingeschaltet werden. Ohne Umschreiben
  sucht die Website nur mit der Frage selbst (bei frei formulierten Fragen etwas schlechter). Beim Umschreiben hält die
  Anwendung die letzten bis zu 2 000 Fragen mit Umschreibung im Arbeitsspeicher (bis zum Neustart), nicht in der
  Datenbank.

### 5.2 Auskunft (geplant kostenpflichtig)
- Die Frage wird per **POST** übertragen (nicht in der Adresse, nicht im Browserverlauf).
- Sie geht **zusammen mit dem Wortlaut der gefundenen Vorschriften an das Sprachmodell** – im Betrieb vorgesehen
  **Anthropic-API (USA)**. **Fragen können personenbezogene Daten enthalten** (Namen, Gesundheit, Aufenthaltsstatus,
  Straftaten, finanzielle Lage), auch besondere Kategorien nach Art. 9 DSGVO. Die Website fordert solche Angaben nicht an,
  verhindert sie aber auch nicht.
- Frage und Antwort werden **nicht in der Datenbank gespeichert**. Nach einem Sprachwechsel ist die Antwort weg.
- Protokoll der Anwendung je Auskunft: Status, Sprache, Zahl der Verweise, Dauer, Modell – **ohne Text der Frage und
  der Antwort**; bei einer erfundenen Vorschrift zusätzlich diese Vorschrift und das Modell.
- **IP-Adresse**: für die Begrenzung (5 Fragen / 10 Minuten) im Arbeitsspeicher, höchstens 10 Minuten.
- **Zähler der Absagen**: Abkürzung des Gesetzes und Datum (welche Gesetze Nutzer brauchen) – ohne Frage, ohne IP.
- **Anthropic-API ist bereits im Einsatz** (Organisationskonto des Betreibers in der Anthropic Console, seit
  03.11.2026), und zwar nur für: (a) die Übersetzung von **Überschriften der Gesetze** (nur Gesetzestexte, keine
  personenbezogenen Daten) und (b) **Tests der Auskunft durch den Betreiber mit Testfragen** – ohne echte Nutzer.
  Nutzerfragen gehen derzeit nicht an Anthropic. Was Anthropic zu Training, Aufbewahrung, DPA usw. veröffentlicht:
  Abschnitt 5.4.

### 5.3 Cookies, Speicher, Dritte
| Cookie | Zweck | Gesetzt wann | Dauer |
|---|---|---|---|
| `gp_lang` | gewählte Sprache | nur nach Klick auf eine Sprache im Sprachwähler | 1 Jahr |
| `gp_lang_hint` | Hinweis „Diese Seite gibt es auch auf …“ ausgeblendet | nur nach Schließen des Hinweises | 1 Jahr |
| `.AspNetCore.Antiforgery.*` | Schutz von Formularen (CSRF), vom Framework ASP.NET Core | **beim Aufruf jeder Seite** (geprüft 03.11.2026 lokal; HttpOnly, SameSite=Strict) | Sitzung |

- Die Sprache wird beim ersten Besuch aus der Browsereinstellung (Accept-Language) gewählt; nichts wird gespeichert.
- **Keine Analyse- oder Werbe-Tracker**, keine Einbindung von Google Fonts (Schriften liegen auf dem eigenen Server),
  keine externen Skripte außer dem eigenen.
- **Übersetzung von Überschriften** (Überschriften der Vorschriften, Namen der Gesetze und der Gliederungsabschnitte;
  keine personenbezogenen Daten) über die Anthropic-API: am 03.11.2026 einmalig für alle Gesetze, danach beim täglichen
  Import für neue und geänderte Überschriften (Kostengrenze 1 USD je Lauf). Auf der Website als „automatische
  Übersetzung“ gekennzeichnet.

### 5.4 Anthropic: Angaben aus offiziellen Dokumenten (abgerufen am 03.11.2026)

Von Claude Code zusammengestellt; nur Zitate mit Quelle, ohne Bewertung. Bitte prüfen Sie die Quellen selbst – die
Seiten können sich ändern.

| Thema | Angabe von Anthropic | Quelle |
|---|---|---|
| Training mit API-Daten | „By default, we will not use your inputs or outputs from our commercial products“ (u. a. Anthropic API). Ausnahme: ausdrückliches Feedback (z. B. Daumen hoch/runter) – „then we may use your chats and coding sessions to train our models“, Feedback wird „up to 5 years“ gespeichert. | [privacy.claude.com – Is my data used for model training?](https://privacy.claude.com/en/articles/7996868-is-my-data-used-for-model-training) (Stand 18.08.2026) |
| Training (Vertrag) | „Anthropic may not train models on Customer Content from Services.“ (Commercial Terms, Abschnitt B) | [Commercial Terms of Service](https://www.anthropic.com/legal/commercial-terms) (gültig ab 17.06.2025) |
| Development Partner Program | Freiwillige Teilnahme (Opt-in); betrifft „only your Claude Code input and output tokens from the first-party Claude API“, Speicherung „up to two years“. Ob das Konto des Betreibers teilnimmt, ist nicht bekannt – in der Console zu prüfen. | [support.claude.com – Development Partner Program](https://support.claude.com/en/articles/11174108-about-the-development-partner-program) (ohne Datum) |
| Aufbewahrung | „we automatically delete inputs and outputs on our backend within 30 days of receipt or generation“ – außer bei anderer Vereinbarung (z. B. ZDR) oder zur Durchsetzung der Nutzungsrichtlinie: bei Markierung durch automatische Systeme Ein-/Ausgaben „up to 2 years“, „trust and safety classification scores for up to 7 years“. | [privacy.claude.com – How long do you store my organization's data?](https://privacy.claude.com/en/articles/7996866-how-long-do-you-store-my-organization-s-data) (Stand 01.07.2026) |
| Auftragsverarbeitung (DPA) | Der DPA „is incorporated into and forms part of the Anthropic Commercial Terms of Service“; „When you accept Anthropic's Commercial Terms of Service, you also accept our DPA.“ | [Data Processing Addendum](https://www.anthropic.com/legal/data-processing-addendum) (gültig ab 24.02.2025); [privacy.claude.com – DPA](https://privacy.claude.com/en/articles/7996862-how-do-i-view-and-sign-your-data-processing-addendum-dpa) (16.03.2026) |
| Standardvertragsklauseln | Die SCC (Modul 2 und/oder 3, Durchführungsbeschluss (EU) 2021/914) „are hereby incorporated by reference and will be deemed to have been executed by the parties“; anwendbares Recht und Gerichtsstand der SCC: Irland. Unterauftragsverarbeiter: anthropic.com/subprocessors. | [Data Processing Addendum](https://www.anthropic.com/legal/data-processing-addendum) |
| EU-US Data Privacy Framework | **Nicht gefunden.** DPA, Datenschutzerklärung (nennt Angemessenheitsbeschlüsse und SCC) und Hilfeartikel erwähnen das DPF nicht. Die Liste auf dataprivacyframework.gov konnte nicht automatisch gelesen werden – **bitte manuell prüfen**. | [Privacy Policy](https://www.anthropic.com/legal/privacy) (gültig ab 10.09.2026); [DPF-Liste](https://www.dataprivacyframework.gov/list) |
| Verarbeitung in der EU (direkte API) | „Inference geo: Only "us" and "global" are available. Workspace geo: Only "us" is currently available.“ („global“ = „may run in any available geography“; Workspace geo = Speicherung „at rest“.) | [Data residency](https://platform.claude.com/docs/en/manage-claude/data-residency) (ohne Datum) |
| Verarbeitung in der EU (Cloud) | Über Amazon Bedrock (EU-Inference-Profile, z. B. eu-central-1 Frankfurt) und Google Cloud (Endpoint „eu“: „Requests go to any region in … the European Union“) möglich, jeweils ca. +10 % Preis; dort ist laut Anthropic der Cloud-Anbieter „the data processor“. | [API and data retention](https://platform.claude.com/docs/en/manage-claude/api-and-data-retention); [Claude in Amazon Bedrock](https://platform.claude.com/docs/en/build-with-claude/claude-in-amazon-bedrock); [Google Cloud](https://platform.claude.com/docs/en/build-with-claude/claude-models-on-google-cloud/google-managed) |
| Keine Speicherung (ZDR) | „Under a ZDR arrangement, Anthropic does not store customer prompts or responses at rest after the API response is returned. To request ZDR … contact the Anthropic sales team.“ Einzelne Freischaltung je Organisation; einige Funktionen ausgenommen; „Even with ZDR … if a chat or session is flagged, Anthropic may retain inputs and outputs for up to 2 years.“ | [API and data retention](https://platform.claude.com/docs/en/manage-claude/api-and-data-retention) (ohne Datum) |
| Vertragspartner | „"Anthropic" means Anthropic Ireland, Limited if Customer resides in the European Economic Area … Switzerland or UK, and Anthropic, PBC if Customer resides anywhere else.“ Recht und Gerichte: Irland. | [Commercial Terms of Service](https://www.anthropic.com/legal/commercial-terms) |
| Workspaces, Ausgabenlimit | API-Schlüssel können auf einen Workspace beschränkt werden; „Spend limits: Cap monthly spending for a workspace“. Für den Server ist ein eigener Workspace mit Monatslimit geplant. | [Workspaces](https://platform.claude.com/docs/en/manage-claude/workspaces) (ohne Datum) |

## 6. Fragen an Sie

### Stufe A – für den Start des kostenlosen Teils (Gesetze lesen, Suche, Glossar) – bitte zuerst

**Inhalte und Name**
- A1. Dürfen die Texte von gesetze-im-internet.de so übernommen und angezeigt werden (amtliche Werke, § 5 UrhG)?
- A2. **Name der Website:** Bitte prüfen Sie „GesetzPortal“ (oder einen anderen Namen, den wir Ihnen nennen) als
  Marke – Kollision mit eingetragenen Marken oder Unternehmenskennzeichen, Domain.
- A3. Glossar und automatisch übersetzte Überschriften (in Zukunft auch Themenseiten): Prüfen Sie bitte Stichproben
  oder sagen Sie, wer prüfen sollte.

**Hinweise, Werbung, Impressum**
- A4. Reichen die Hinweise in Abschnitt 4 für den kostenlosen Teil? Welche Formulierungen sollten geändert oder ergänzt
  werden – auch in der russischen Fassung?
- A5. Was dürfen wir auf der Startseite und in Werbung sagen (z. B. „Jeden Verweis prüft ein Programm“, „in Ihrer
  Sprache“, „Gesetze verständlich“) – UWG, irreführende Werbung?
- A6. Dürfen die Hilfestellen (Mieterverein, VdK, Caritas usw.) ohne deren Zustimmung namentlich genannt werden?
- A7. Impressum nach § 5 DDG: Was genau muss der Betreiber (Privatperson) angeben?
- A8. Brauchen wir für den kostenlosen Teil Nutzungsbedingungen (Haftung für Fehler in Suche, Übersetzungen, Glossar)?

**Datenschutz (DSGVO, TDDDG) für den kostenlosen Teil**
- A9. Suchtext in der Adresse (GET), Protokolle und Referer wie in Abschnitt 5.1 beschrieben: ausreichend, oder sollten
  wir etwas ändern?
- A10. Umschreiben der Suche über Anthropic (Abschnitt 5.1, derzeit ausgeschaltet): Unter welchen Voraussetzungen dürfen
  wir es einschalten – jeder Suchtext ginge dann an Anthropic (Abschnitt 5.4)?
- A11. Sind die drei Cookies ohne Einwilligung zulässig (§ 25 TDDDG)? Brauchen wir ein Cookie-Banner?
- A12. Was muss in die Datenschutzerklärung für den kostenlosen Teil (Hosting, Protokolle, Übersetzung von Überschriften
  über Anthropic)?
- A13. Speicherdauer der Zugriffsprotokolle des Hosters – was ist angemessen?

**KI-Verordnung (EU AI Act)**
- A14. Sind maschinell übersetzte Überschriften zu kennzeichnen, und reicht die Kennzeichnung „automatische Übersetzung“?

**Ausland**
- A15. Gibt es Pflichten, weil sich die Website an Menschen in anderen Ländern und in anderen Sprachen richtet?

### Stufe B – für die kostenpflichtige Auskunft (ausgeschaltet; kann warten)

**Rechtsdienstleistungsgesetz (RDG)**
- B1. Ist die automatisch erstellte „Auskunft“ (Abschnitt 3) eine Rechtsdienstleistung nach § 2 RDG – kostenlos und
  kostenpflichtig? Wenn ja: unter welchen Voraussetzungen ist das Angebot zulässig, und was müsste sich ändern?
- B2. Dürfen wir für diese Auskünfte Geld nehmen (Pakete)? Ändert ein Preis die Bewertung?
- B3. Ändert das Qualitätsziel „Niveau einer Juristin / eines Juristen“ etwas an der Bewertung – auch wenn es nur intern ist?
- B4. Sind die Bestandteile „So habe ich Ihre Frage verstanden“, „Ergebnis“, „Frist“ und „Wo Sie Hilfe bekommen“ unbedenklich?

**Datenschutz**
- B5. Übermittlung der Fragen (mit möglichen Gesundheits-, Aufenthalts- und Strafdaten) an Anthropic: Was ist nötig
  (Rechtsgrundlage, Einwilligung, Auftragsverarbeitung – DPA und SCC laut Abschnitt 5.4, Datenschutz-Folgenabschätzung)?
  Reichen die Angaben in Abschnitt 5.4, oder brauchen wir EU-Verarbeitung (Cloud-Anbieter) oder ZDR? Müssen wir Nutzer
  vor dem Absenden warnen, keine persönlichen Daten zu schreiben?
- B6. Speicherdauer der IP-Adresse für die Begrenzung (10 Minuten im Arbeitsspeicher) – angemessen?
- B7. Was muss zusätzlich in die Datenschutzerklärung (Auskunft, Anthropic, Zahlungsanbieter)?

**KI-Verordnung**
- B8. Welche Pflichten haben wir als Betreiber/Anbieter dieses Systems (Transparenz, Kennzeichnung KI-generierter
  Inhalte, Art. 50)? Reicht der Hinweis unter jeder Auskunft?

**Barrierefreiheit**
- B9. Gilt das Barrierefreiheitsstärkungsgesetz (BFSG) für die kostenpflichtige Auskunft (Dienstleistung im
  elektronischen Geschäftsverkehr)? Gilt die Ausnahme für Kleinstunternehmen, und was müssten wir sonst erfüllen?

**Bedingungen und Bezahlung**
- B10. Nutzungsbedingungen (AGB): Haftung für fehlerhafte Auskünfte, Ausschlüsse, anwendbares Recht für Nutzer im Ausland.
- B11. Widerrufsrecht bei digitalen Leistungen (Pakete), Preisangaben (PAngV), Gestaltung des Bestellknopfs (§ 312j BGB).
- B12. **Ehrliche Absage:** Soll eine Auskunft vom Paket abgezogen werden, wenn die Website ehrlich sagt „keine Grundlage
  in den Gesetzen“ oder „Antwort nicht zuverlässig“ (erfundene Vorschrift)? Was ist zulässig und fair?

Steuerliche Fragen (Gewerbe, Umsatzsteuer/OSS, Kleinunternehmer) gehen an eine Steuerberaterin / einen Steuerberater:
`Fragen-Steuerberater.md`.

## 7. Anlagen
- `README-ru.md` – Kurzfassung für den Betreiber (Russisch).
- `Fragen-Steuerberater.md` – Fragen an die Steuerberatung (für später, wenn die Auskunft kostenpflichtig wird).
- Bildschirmfotos: `docs/design/` (siehe Abschnitt 4).
- Projektentscheidungen: `docs/decisions.md` (insbesondere D10, D11, D13, C2, C10, C11, T1), Kosten- und Preisvarianten:
  `docs/monetization-2026-11.md`.
