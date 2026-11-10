# GesetzPortal – Sachstand und Fragen für die rechtliche Prüfung

Stand: 3. November 2026 (abends ergänzt), 4. November 2026: Stufe C (Lernbereich). Erstellt von Claude Code (KI-Assistent des Betreibers) auf Grundlage des
Quellcodes und der Projektdokumentation. **Dieses Dokument enthält nur Tatsachen über die Website und Fragen – keine
rechtlichen Bewertungen.** Arbeitstitel der Website: „GesetzPortal“ (Name und Domain noch offen).

> **Bitte an Sie:** Die Fragen in Abschnitt 6 sind in zwei Stufen geteilt. **Bitte prüfen Sie zuerst Stufe A** – sie
> wird für den Start des kostenlosen Teils gebraucht (Gesetze lesen, Suche, Glossar). **Stufe B** betrifft die
> kostenpflichtige Auskunft; sie ist ausgeschaltet und kann warten. **Stufe C** betrifft den geplanten Lernbereich
> (Einbürgerungstest) und wird vor dessen Start gebraucht.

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
   Begründung, Vorschriften (zum Nachlesen, Links öffnen sich in neuem Tab), „Mögliche Anlaufstellen für eine persönliche Beratung“, KI-Hinweis, „Fehler melden“.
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
| Über dem Knopf „Antwort erhalten“ und im Formular der Auskunft (seit 03.11.2026, deutlich hervorgehoben) | Die Antwort erstellt eine KI. Ihre Frage wird an Anthropic (USA) übermittelt. Bitte geben Sie keine Namen, Adressen, Ausweis- oder Aktenzeichen, Angaben zur Gesundheit oder zu Vorstrafen an. | Ответ составляет ИИ. Ваш вопрос передаётся компании Anthropic (США). Не указывайте имена, адреса, номера документов, сведения о здоровье и судимостях. |
| Zusatz zu allen Übersetzungshinweisen (seit 03.11.2026) | Die Übersetzung dient ausschließlich der Orientierung und kann Fehler enthalten. | Перевод служит только для ориентации и может содержать ошибки. |
| Überschrift des Hilfeblocks (seit 03.11.2026, vorher „Wo Sie Hilfe bekommen“) | Mögliche Anlaufstellen für eine persönliche Beratung – darunter: „Die genannten Stellen sind keine Partner dieser Website; die Liste dient nur der Orientierung.“ | Куда можно обратиться за личной консультацией — «Названные организации не являются партнёрами сайта; перечень — только для ориентации.» |
| Vorschrift, Themenseite, unter jeder Auskunft (seit 03.11.2026) | Link „Fehler melden“ → Formular: „Bitte keine persönlichen Daten angeben. Gespeichert werden nur Ihr Text und die Adresse der Seite – ohne Name, E-Mail und IP-Adresse.“ | «Сообщить об ошибке» → форма: «Не указывайте личные данные…» |
| Hilfestellen (Inhalt) | Nennt Mietervereine, Verbraucherzentralen, Gewerkschaften, Sozialverbände (VdK, SoVD), Migrationsberatung, Lohnsteuerhilfevereine, Rechtsanwälte und Beratungshilfe beim Amtsgericht – je nach Rechtsgebiet. | |

Bildschirmfotos (Russisch, hell): Startseite `../design/2026-11-02-home/`, Suchergebnisse mit Knopf und
Preis-Platzhalter `../design/2026-11-03-search/5-ru-search-first5-phone.png` und `6-…-desktop.png`, Auskunft
`../design/2026-11-03-frage/2-ru-answer-desktop.png`, Absage mit Hinweisen `../design/2026-11-03-frage/3-ru-no-basis-hints-desktop.png`,
Vorschrift `../design/2026-11-03-reading/8-ru-573-desktop.png`. Neue Fotos dieses Stands: `../design/2026-11-03-afternoon/`.

## 5. Welche Daten die Website verarbeitet und wohin sie gehen

Stand des Quellcodes. Hosting und Server-Protokolle des künftigen Anbieters sind noch nicht festgelegt.

### 5.1 Suche (kostenlos)
- **Seit 03.11.2026 (abends):** Die Frage wird **per Formular (POST)** gesendet und **nicht in die Adresse** geschrieben.
  Die Ergebnisse öffnen sich unter `/ru/suche/{zufällige Nummer}`; der Server hält die Frage dafür **nur im
  Arbeitsspeicher**, höchstens 1 Stunde nach dem letzten Öffnen, längstens 6 Stunden, nicht in der Datenbank. Der Titel
  der Seite (Browserverlauf) enthält die Frage nicht mehr. Fertige Beispielfragen (Themen, Glossar) sind Links mit dem
  Text in der Adresse und werden sofort auf eine solche Nummer umgeleitet.
- **Technische Protokolle:** 7 Tage, dann automatische Löschung (Einstellung des künftigen Servers, Plan
  `docs/deploy-plan-2026-11.md`).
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
- **„Fehler melden“** (seit 03.11.2026): gespeichert werden nur der Text des Nutzers und die Adresse der Seite (ohne
  Parameter) mit Datum – keine IP-Adresse, kein Name, keine E-Mail; Grenze von 30 Meldungen je 10 Minuten für die ganze
  Website (ohne IP); Löschung nach 6 Monaten durch den täglichen Import.
- **Entwürfe** von Impressum und Datenschutzerklärung nach diesem Stand: `Impressum-Entwurf.de.md`,
  `Datenschutz-Entwurf.de.md` (Rechtsgrundlagen offen gelassen – bitte ergänzen oder korrigieren).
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

### 5.5 Variante: Umschreiben der Suche über Claude in einer EU-Region (abgerufen am 03.11.2026)

Vom Betreiber gewünschte Variante für Frage A10: Claude nicht über die Anthropic-API (Verarbeitung „global“ oder USA),
sondern über einen Cloud-Anbieter mit Verarbeitung in der EU. Nur Angaben der Anbieter mit Quelle, ohne Bewertung.
**Wichtig:** Das API-Guthaben des Betreibers bei Anthropic (Max) gilt dort nicht – Abrechnung über AWS bzw. Google.

| Thema | AWS Amazon Bedrock | Google Cloud Vertex AI |
|---|---|---|
| Modelle in der EU | Claude Haiku 5.5, Sonnet 5.5, Opus 5.5 aus Frankfurt (eu-central-1) **nur über das EU-Inferenzprofil** (`eu.anthropic.claude-haiku-5-5` usw.), das an „eu-central-1 (Frankfurt), eu-north-1 (Stockholm), eu-south-1 (Milan), eu-south-2 (Spain), eu-west-1 (Ireland), eu-west-3 (Paris)“ verteilt; Opus 5.5 in einer einzigen Region: „eu-west-2 (London) only“. [Modellkarten](https://docs.aws.amazon.com/bedrock/latest/userguide/model-card-anthropic-claude-haiku-5-5.html), [Inference profiles](https://docs.aws.amazon.com/bedrock/latest/userguide/inference-profiles-support.html) | Haiku, Sonnet, Opus 5.5 über den Multi-Region-Endpoint `eu` („any region in the European Union“, Liste der Regionen nicht gefunden). Einzelregionen nur bis Sonnet 4.6 (`europe-west1`); Frankfurt (europe-west3): nicht gefunden. [Claude Haiku 5.5](https://docs.cloud.google.com/gemini-enterprise-agent-platform/models/partner-models/claude/haiku-5-5), [Google-managed](https://platform.claude.com/docs/en/build-with-claude/claude-models-on-google-cloud/google-managed) |
| Preis Haiku 5.5 (je 1 Mio. Token Eingabe / Ausgabe) | 0,11 / 0,55 USD (EU-Profil; Anthropic-API global: 0,10 / 0,50) – „Regional and multi-region endpoints include a 10 percent premium“ | 0,11 / 0,55 USD (EU Multi-Region); Batch EU 0,055 / 0,275 |
| Preis Sonnet 5.5 / Opus 5.5 | 2,20 / 11 bzw. 4,40 / 22 USD | ebenso |
| Quellen Preise | [Anthropic pricing](https://platform.claude.com/docs/en/about-claude/pricing); [AWS Price List eu-central-1](https://pricing.us-east-1.amazonaws.com/offers/v1.0/aws/AmazonBedrockFoundationModels/current/eu-central-1/index.json) (12.10.2026) | [Vertex partner models pricing](https://cloud.google.com/model-garden/partner-models/pricing) (Zuordnung der Tabellen zu den Reitern von Claude Code aus der Reihenfolge erschlossen) |
| Vertrag / Auftragsverarbeitung | AWS Customer Agreement und Service Terms; „These Service Terms incorporate the AWS Data Processing Addendum“ (§ 1.14.1); Claude ist „Third-Party Content“ (§ 50.12.1). Zusätzlich „Anthropic on Bedrock – Commercial Terms“: Vertragspartner im EWR „Anthropic Ireland, Limited“, „not for consumer use“, „Anthropic may not train models on Customer Content“. [Service Terms](https://aws.amazon.com/service-terms/), [Third-party models](https://aws.amazon.com/legal/bedrock/third-party-models/) | Google Cloud Terms und Cloud Data Processing Addendum: „Google is a processor and Customer is a controller or processor“ (§ 4.1). [CDPA](https://cloud.google.com/terms/data-processing-addendum) |
| Zugriff von Anthropic auf Anfragen | „Model providers don't have any access to those accounts … they don't have access to … customer prompts and completions.“ [Data protection](https://docs.aws.amazon.com/bedrock/latest/userguide/data-protection.html) | „Customer prompts and model responses are not shared with third-parties“; „Your data is stored at rest within the selected region or multi-region“. [Use partner models](https://docs.cloud.google.com/gemini-enterprise-agent-platform/models/partner-models/use-partner-models) |
| Speicherung / Missbrauchserkennung | „Retained inputs and outputs are stored and processed by AWS and are not shared with third-party model providers“; Speicherung bis 30 Tage laut Liste nur für Claude Fable 5/5.1; Modus `none` = „Zero data retention“. [Abuse detection](https://docs.aws.amazon.com/bedrock/latest/userguide/abuse-detection.html), [Data retention](https://docs.aws.amazon.com/bedrock/latest/userguide/data-retention.html) | Training: „Google won't use your data to train … without your prior permission“. [Data governance](https://docs.cloud.google.com/vertex-ai/generative-ai/docs/data-governance). Speicherung zur Missbrauchserkennung für Claude: nicht gefunden. |
| Konto als Privatperson | „There is no difference in account type or functionality“ zwischen privat und geschäftlich; Steuernummer entscheidet B2B/B2C. [Account](https://docs.aws.amazon.com/accounts/latest/reference/manage-acct-creating.html) | In der EU Kontotyp standardmäßig „Business“, wählbar „Individual Entrepreneur“, später nicht änderbar; rein privat: nicht gefunden. [VAT](https://docs.cloud.google.com/billing/docs/resources/vat-overview) |
| Einrichtung | Einmaliges Formular „First Time Use (FTU)“ für Anthropic (Anwendungsfall, Website), Zahlungsmittel nötig; „pay-per-token access with no commitment“. [Model access](https://docs.aws.amazon.com/bedrock/latest/userguide/model-access.html) | Modell in Model Garden freischalten (Rolle `consumerprocurement.entitlementManager`, Nutzungsbedingungen); Pay-as-you-go; Mindestumsatz: nicht gefunden. |

**Variante „Genauer suchen“ (Vorschlag des Betreibers, 04.11.2026):** Das Sprachmodell wird **nicht automatisch**
eingeschaltet. Unter den Suchergebnissen steht ein Knopf **„Genauer suchen“** mit dem Hinweis davor, dass die Frage dann
von einer KI bearbeitet wird (Anthropic – je nach Ausgestaltung in der EU über AWS/Google oder in den USA). Erst nach
diesem Klick wird die Frage an das Modell gesendet und die Suche mit den umgeschriebenen Begriffen wiederholt. Ohne
Klick bleibt alles auf dem eigenen Server (Abschnitt 5.1). Noch nicht gebaut.

Zum Vergleich der Kosten: Das Umschreiben einer Suchfrage mit Haiku braucht einige Hundert Token – größenordnungsmäßig
0,0001 USD je Suche (Schätzung aus den Proben vom 01.11.2026).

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
- A9. Suche per Formular mit kurzer Ergebnisadresse, Speicherung der Frage im Arbeitsspeicher (bis 6 Stunden), Protokolle
  7 Tage, Referer wie in Abschnitt 5.1: ausreichend, oder sollten wir etwas ändern?
- A10. Umschreiben der Suche über Anthropic (Abschnitt 5.1, derzeit ausgeschaltet): Unter welchen Voraussetzungen dürfen
  wir es einschalten – jeder Suchtext ginge dann an Anthropic (Abschnitt 5.4)? Ändert sich die Bewertung, wenn wir Claude
  über AWS Bedrock oder Google Cloud mit Verarbeitung in der EU nutzen (Abschnitt 5.5)?
- A16. **Variante „Genauer suchen“** (Abschnitt 5.5): Ist es zulässig, die Frage nur nach diesem ausdrücklichen Klick
  mit dem Hinweis davor an das Modell zu übermitteln? Reicht das als Einwilligung bzw. Grundlage – für die Verarbeitung
  in der EU und in den USA? Was muss im Hinweis stehen?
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
- B4. Sind die Bestandteile „So habe ich Ihre Frage verstanden“, „Ergebnis“, „Frist“ und „Mögliche Anlaufstellen für eine persönliche Beratung“ unbedenklich?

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
- B13. **§ 6 RDG – kostenlose Auskünfte neben kostenpflichtigen Paketen** (Ergänzung 05.11.2026): Nach § 6 Abs. 1 RDG
  sind nur Rechtsdienstleistungen erlaubt, „die nicht im Zusammenhang mit einer entgeltlichen Tätigkeit stehen“. Wenn
  es kostenpflichtige Pakete gibt: Sind dann auch einzelne **kostenlose** Auskünfte (z. B. „drei Fragen gratis“ oder
  eine kostenlose Auskunftsstufe vor dem Start der Pakete) „im Zusammenhang mit einer entgeltlichen Tätigkeit“ – also
  nicht nach § 6 RDG erlaubt? Und falls § 6 RDG überhaupt greift: Wie wäre die Anforderung des § 6 Abs. 2 RDG (Person
  mit Befähigung zum Richteramt oder Anleitung durch sie) bei automatisch erzeugten Auskünften zu erfüllen? Hinweis:
  Die Zulässigkeit hängt zuerst an B1 (ist die Auskunft überhaupt eine Rechtsdienstleistung nach § 2 Abs. 1 RDG?).
  Betreiberentscheidung bisher (D29): die Auskunft bleibt ausgeschaltet, bis Ihre Antwort vorliegt.

### Stufe C – Lernbereich: Vorbereitung auf den Test „Leben in Deutschland“ / Einbürgerungstest (geplant, noch nicht gebaut)

**Vorhaben:** kostenloser Bereich mit allen 460 Fragen (300 allgemeine, 16 × 10 Länderfragen), Lernen nach Themen und
Probeprüfung wie im echten Test (33 Fragen, 60 Minuten, 17 richtig – § 1 EinbTestV). Zu jeder Frage eine Erläuterung in
der Sprache der Oberfläche, wo möglich mit Verweis auf eine Norm (GG, StAG, BWahlG …). Fragen und Antworten **wörtlich,
ohne Änderungen, mit Quellenangabe**. Hinweis „nicht amtlich, kein Angebot des BAMF“. Keine Registrierung; der
Lernfortschritt bleibt im Browser.

**Quellen und Stand (Vergleich vom 04.11.2026, `docs/eval/einbuergerungstest-katalog-2026-11-04/`):**
- Anlage 1 der EinbTestV (Verordnung, BGBl. I 2008 Nr. 35 Anlageband; zuletzt geändert durch die 2. ÄndVO vom
  21.06.2024, BGBl. 2024 I Nr. 211) – auf gesetze-im-internet.de.
- BAMF-PDF „Gesamtfragenkatalog zum Test ‚Leben in Deutschland‘ und zum ‚Einbürgerungstest‘“, Stand 07.05.2025:
  https://www.bamf.de/SharedDocs/Anlagen/DE/Integration/Einbuergerung/gesamtfragenkatalog-lebenindeutschland.pdf
  Darin: „Die Formulierungen von einzelnen Fragen und Antworten können leicht von den verwendeten Originalfragen abweichen.“
- Unterschiede: 134 Fragen, davon **2 mit anderer richtiger Antwort** (Nr. 72: „Olaf Scholz“ in der Anlage, „Friedrich
  Merz“ im BAMF-PDF; Nr. 73: „CDU/CSU und SPD“ bzw. „CDU/CSU und AfD“); sonst Paarformen, Rechtschreibung, Bildnachweise.
- Richtige Antworten sind weder in der Anlage noch im PDF markiert; nur der Online-Test des BAMF (oet.bamf.de) zeigt sie.
- **Entscheidung des Betreibers (04.11.2026):** Richtige Antworten nach dem aktuellen BAMF-Katalog (nach dem tatsächlich
  geprüft wird), nicht nach der veralteten Anlage. **Geändert am 05.11.2026:** Text der Fragen nach der Anlage, aus dem
  BAMF-PDF nur geänderte Tatsachen (Nr. 72, 73) – siehe C7.

**Fragen:**
- C1. Dürfen Fragen und Antworten aus dem **BAMF-PDF** wörtlich auf der Website wiedergegeben werden – als anderes
  amtliches Werk (§ 5 Abs. 2 UrhG, mit Änderungsverbot und Quellenangabe nach §§ 62, 63 UrhG)? Oder nur der Text der
  Anlage 1 EinbTestV (§ 5 Abs. 1 UrhG)? Wie ist die Quelle anzugeben?
- C2. Sind **Übersetzungen** der Fragen in die Sprachen der Website und **Erläuterungen** daneben zulässig (§ 62 Abs. 2
  UrhG: Übersetzungen, „soweit der Benutzungszweck es erfordert“)?
- C3. **Bilder in 43 Fragen:** Wappen des Bundes, der DDR und der 16 Länder, Landeskarten, EU-Flagge, Stimmzettel,
  Karte der Besatzungszonen, Fotos (im BAMF-PDF z. B. „© Deutscher Bundestag/Achim Melde“, „© Bundesregierung/Richard
  Schulze-Vorberg“; laut Impressum des BAMF gehören Bilder dem BAMF, soweit nicht anders angegeben; der Online-Test nennt
  „Copyright © 2008 BAMF“ und Bilder vom IQB). Dürfen wir die Bilder aus dem PDF oder aus dem BGBl-Anlageband zeigen?
  Gilt § 5 Abs. 1 UrhG auch für Fotos in der Anlage einer Verordnung? Ist das Zeigen von Wappen zu Lernzwecken eine
  „Benutzung“ im Sinne von § 124 OWiG bzw. der Landeswappengesetze? Falls nein: Was ist die sichere Alternative (Bild
  durch Beschreibung ersetzen, eigene Zeichnung, gemeinfreie Abbildungen)?
- C4. Name und Hinweis: Ist „Vorbereitung auf den Test ‚Leben in Deutschland‘ / Einbürgerungstest – nicht amtlich, kein
  Angebot des BAMF“ ausreichend gegen Verwechslung mit dem amtlichen Angebot (UWG)?
- C5. Haftung, falls eine von uns ermittelte „richtige Antwort“ oder Erläuterung falsch ist – reichen ein Hinweis und
  die Nutzungsbedingungen aus A8?
- C6. Bestätigen Sie bitte, dass allgemeine Erläuterungen zu Testfragen (ohne Bezug auf einen Einzelfall) keine
  Rechtsdienstleistung nach § 2 RDG sind (vgl. § 2 Abs. 3 Nr. 5 RDG: „an die Allgemeinheit gerichtete Darstellung und
  Erörterung von Rechtsfragen … in den Medien“ – gilt das auch für Themenseiten und den Briefe-Ratgeber?).
- C7. **Datenbankrecht (§§ 87a–87c UrhG)** (Ergänzung 05.11.2026): Kann der BAMF-Fragenkatalog (PDF und Online-Test
  oet.bamf.de) als **Datenbank** des BAMF geschützt sein (§ 87a Abs. 1 UrhG: wesentliche Investition in Beschaffung,
  Überprüfung oder Darstellung) – auch wenn die Fragen selbst als amtliche Werke frei sind? Wäre die Übernahme aller 460
  Fragen in der BAMF-Fassung eine Vervielfältigung/öffentliche Wiedergabe eines „wesentlichen Teils“ (§ 87b Abs. 1 UrhG)?
  Gilt § 5 UrhG für Datenbanken einer Behörde entsprechend? **Unser Vorgehen bis zu Ihrer Antwort (Betreiberentscheidung
  05.11.2026, D43/E12):**
  - **Variante 1 (eingestellt):** Grundlage ist der Text der **Anlage 1 EinbTestV** (Verordnung, § 5 Abs. 1 UrhG). Aus dem
    BAMF-PDF übernehmen wir nur die geänderten **Tatsachen** in zwei Fragen (Nr. 72 „Friedrich Merz“, Nr. 73 „CDU/CSU und
    AfD“), weil sonst die richtige Antwort falsch wäre. Die übrigen rein sprachlichen Abweichungen des PDF (Paarformen,
    Rechtschreibung) übernehmen wir nicht. Für die monatliche Prüfung auf eine neue PDF-Fassung speichern wir nur
    **Prüfsummen** (Hashwerte) der BAMF-Fragen, nicht deren Text.
  - **Variante 2 (vorbereitet, ausgeschaltet):** die BAMF-Fassung aller 128 abweichenden Fragen wie im PDF. Der Text liegt
    nur im nicht öffentlichen Projektarchiv und wird auf der Website nur bei dieser Einstellung gezeigt.
  - Bitte sagen Sie, ob Variante 1 unbedenklich ist, ob Variante 2 zulässig wäre und ob schon das Speichern der
    BAMF-Fassung im nicht öffentlichen Archiv ein Problem ist.
- C8. **Bildbeschreibungen** (Ergänzung 05.11.2026): Statt der 43 Bilder zeigen wir bisher die **Bildbeschreibungen aus
  dem BAMF-PDF** (Alternativtexte für Barrierefreiheit, 100 Texte, z. B. Beschreibung eines Wappens) und die Bildnachweise.
  Fallen diese Beschreibungen unter § 5 UrhG bzw. unter C7? Alternative: eigene kurze Beschreibungen (entscheidet der
  Betreiber).

### KI-Verordnung: Kennzeichnung (Ergänzung 05.11.2026, für Stufe A und C)

**Was wir tun (D42):** Erläuterungen zu den Testfragen, Themenseiten, Erläuterungen im Glossar und (künftig) der
Briefe-Ratgeber werden mit Hilfe von KI erstellt. Jede dieser Seiten trägt den Satz „Erstellt mit Hilfe von KI.“
(in der Sprache der Seite). Für jeden Text halten wir fest, ob und wann der Betreiber ihn geprüft hat; geprüfte Texte
tragen „Erstellt mit Hilfe von KI, redaktionell geprüft am <Datum>.“ Ändert sich ein geprüfter Text, entfällt der
Vermerk automatisch. Überschriften-Übersetzungen tragen „automatische Übersetzung“ (A14).

**Rechtsstand nach unserer Recherche (bitte bestätigen):**
- Verordnung (EU) 2024/1689 (KI-Verordnung), **Art. 50 gilt ab 02.08.2026** (Art. 113).
  - Art. 50 Abs. 2: Anbieter von KI-Systemen, die synthetische Text-, Bild-, Audio- oder Videoinhalte erzeugen, sorgen
    dafür, dass die Ausgaben in maschinenlesbarem Format gekennzeichnet und als künstlich erzeugt erkennbar sind.
  - Art. 50 Abs. 4 UAbs. 2: Betreiber eines KI-Systems, das Text erzeugt oder manipuliert, der veröffentlicht wird, um
    die Öffentlichkeit über Angelegenheiten von öffentlichem Interesse zu informieren, legen offen, dass der Text künstlich
    erzeugt oder manipuliert wurde – **außer** der Text wurde einer menschlichen Überprüfung oder redaktionellen Kontrolle
    unterzogen **und** eine natürliche oder juristische Person trägt die redaktionelle Verantwortung für die
    Veröffentlichung. Eine Übergangsfrist für Abs. 4 haben wir nicht gefunden.
- **Verordnung (EU) 2026/1744** vom 8. Juli 2026 („Digital-Omnibus“ zur KI; ändert u. a. die Verordnung (EU) 2024/1689),
  ABl. L 2026/1744 vom 24.07.2026, in Kraft seit 27.07.2026 – **auf EUR-Lex gefunden und bestätigt**:
  https://eur-lex.europa.eu/legal-content/DE/TXT/?uri=CELEX:32026R1744 (ELI: http://data.europa.eu/eli/reg/2026/1744/oj).
  Nach unserer Lesart: Art. 50 Abs. 1–6 unverändert; neuer **Art. 111 Abs. 4**: KI-Systeme, die vor dem 02.08.2026 in
  Verkehr gebracht wurden, müssen Art. 50 Abs. 2 erst **bis 02.12.2026** erfüllen; Hochrisiko-Pflichten nach Anhang III
  ab 02.12.2027, nach Anhang I ab 02.08.2028; Art. 4 (KI-Kompetenz) abgeschwächt.
- Leitlinien der Kommission zu Art. 50 (20.07.2026; förmlicher Status nicht bestätigt) und Verhaltenskodex zur
  Kennzeichnung KI-erzeugter Inhalte (Endfassung 10.06.2026).
- Deutschland: Gesetz zur Durchführung der KI-Verordnung (KI-MIG), BGBl. 2026 I Nr. 223 vom 28.07.2026
  (https://www.recht.bund.de/bgbl/1/2026/223/VO.html); die Zuständigkeit der Bundesnetzagentur als Marktüberwachung haben
  wir aus dem amtlichen Text nicht bestätigt.

**Fragen:**
- C9. Sind wir für unsere Texte **Betreiber** im Sinne von Art. 50 Abs. 4 (wir nutzen fremde Modelle: Claude über die
  Anthropic-API, lokal gemma)? Fallen Themenseiten, Test-Erläuterungen, Glossar und Briefe-Ratgeber unter „Angelegenheiten
  von öffentlichem Interesse“? Reicht der Satz „Erstellt mit Hilfe von KI“ unter dem Text als Offenlegung (Art. 50 Abs. 5:
  „klar und eindeutig“, spätestens bei der ersten Interaktion oder Aussetzung)?
- C10. Reicht die Prüfung durch den Betreiber mit Vermerk „redaktionell geprüft am …“ für die **Ausnahme** in Art. 50
  Abs. 4 UAbs. 2 – und sollten wir den Vermerk trotzdem behalten? Muss die redaktionelle Verantwortung im Impressum
  genannt werden (Verbindung zu § 18 Abs. 2 MStV, siehe Impressum-Entwurf)?
- C11. **Art. 50 Abs. 2:** Trifft uns die Pflicht zur maschinenlesbaren Kennzeichnung (wir sind nicht Anbieter des
  Modells, aber die Website gibt KI-Text aus – künftig auch die Auskunft, Stufe B)? Wenn ja: Gilt für uns die Frist
  02.12.2026 (Art. 111 Abs. 4 n. F.) oder 02.08.2026, und genügt z. B. ein Kennzeichen im HTML (Attribut/Metadaten)?

### Stufe D – später, nicht für Stufe A: Entscheidungen der Bundesgerichte (Ergänzung 06.11.2026)

> **Bitte erst später prüfen** – nicht Teil des ersten Auftrags (Stufe A). Das Vorhaben ruht, bis das Bundesamt für
> Justiz auf unsere Anfrage zum automatisierten Abruf antwortet (die robots.txt von rechtsprechung-im-internet.de und
> von NeuRIS untersagen ihn derzeit).

**Vorhaben:** Zu den Vorschriften der 22 Kerngesetze sollen die zugehörigen Entscheidungen der sieben Bundesgerichte
verlinkt und angezeigt werden – unverändert, mit Quellenangabe, ohne Zusammenfassung oder Bewertung durch KI. Die
Zuordnung erfolgt über das Feld „Normen" der amtlichen Dokumente. § 5 Abs. 1 UrhG (Wortlaut aus unserer Datenbank):
„Gesetze, Verordnungen, amtliche Erlasse und Bekanntmachungen sowie Entscheidungen und amtlich verfaßte Leitsätze zu
Entscheidungen genießen keinen urheberrechtlichen Schutz."

**Fragen:**
- D1. Sind die Titelzeile und andere Texte der Dokumentationsstellen der Gerichte „amtlich verfasst" im Sinne von § 5
  Abs. 1 UrhG – oder eigene geschützte Werke?
- D2. Ist die Sammlung als Datenbank geschützt (§§ 87a ff. UrhG, vgl. Frage C7 zum BAMF-Katalog)?
- D3. DSGVO: Die Entscheidungen sind von den Gerichten anonymisiert; wir ändern sie nicht. Brauchen wir ein Verfahren,
  um eine Entscheidung auf Wunsch einer Person zu entfernen oder auszublenden, wenn die Anonymisierung unvollständig ist?
- D4. RDG: Ist die Anzeige von Entscheidungen neben einer Vorschrift – ohne Bewertung, als allgemeine Information, nicht
  zum Fall einer bestimmten Person – unbedenklich?

### Stufe E – geplante Funktionen (Ergänzung 07.11.2026; Stufe A betrifft nur E1–E3 und E7)

Der Betreiber baut die übrigen Funktionen jetzt lokal fertig (nichts ist öffentlich); Sie sollen am Ende die fertige
Website im Ganzen prüfen. Die folgenden Fragen betreffen Funktionen, die bisher nicht beschrieben waren.

**Für Stufe A (kostenloses Nachschlagewerk):**
- E1. **Hinweis „Landesrecht“** (gebaut, lokal): Erkennt die Suche, dass eine Frage vor allem Landesrecht betrifft (Schulpflicht,
  Polizei, Kita, Bauordnung, Feiertage …), steht über den Ergebnissen: „Das regeln vor allem die Gesetze der Bundesländer. Auf
  dieser Website steht nur Bundesrecht.“ – dazu Bundesrecht zum Thema oder „Passende Vorschriften des Bundesrechts gibt es
  dazu nicht“ und Links auf die amtlichen Portale der 16 Länder. Ist dieser Hinweis ausreichend und haftungsrechtlich
  unbedenklich (auch wenn die automatische Erkennung irrt)? Dürfen wir auf die Landesportale verlinken (teilweise von juris
  betrieben)?
- E2. **„Nicht gefunden? Frage senden“** (gebaut 08.11.2026, nur lokal; auf der Website ausgeschaltet bis zu Ihrer
  Antwort; Text der Einwilligung im Formular und Datenschutz-Entwurf Abschnitt 6): Der Nutzer schickt freiwillig die Frage, zu der nichts
  gefunden wurde – nur Text, Sprache, Datum, angezeigte Vorschriften; ohne IP, Name, E-Mail; Speicherung 6 Monate; nur zur
  Verbesserung der Suche. Reicht eine Einwilligung (Art. 6 Abs. 1 lit. a DSGVO) per Häkchen mit kurzem Text am Knopf? Fragen
  können besondere Kategorien enthalten (Art. 9) – reicht der Hinweis „keine Namen, Adressen, Aktenzeichen, Gesundheitsdaten“,
  oder ist eine ausdrückliche Einwilligung nach Art. 9 Abs. 2 lit. a nötig? Wie Löschung (Art. 17) ohne Identifizierung – Code
  nach dem Absenden?
- E3. **Suche mit KI-Verständnis der Frage** (Messung 07.11.2026: deutlich bessere Treffer): Variante Claude Haiku über Amazon
  Bedrock mit Verarbeitung nur in der EU (Vertrag mit AWS) statt Anthropic-API (USA) – ändert das die Antwort auf A16?
- E7. **„Genauer suchen“: KI nennt Vorschriften zur konkreten Frage** (gebaut, lokal; Ergänzung 07.11.2026): Nur wenn der
  Nutzer selbst auf „Genauer suchen (mit KI)“ klickt, liest ein Sprachmodell seine Frage (oft eine Schilderung des eigenen
  Falls), ergänzt Rechtsbegriffe und nennt bis zu 5 Vorschriften, die die Frage wahrscheinlich betreffen. Jede genannte
  Vorschrift wird mit der Datenbank abgeglichen (nicht vorhandene werden verworfen); nach oben (unter die ersten 5) kommt sie
  nur, wenn auch die Bedeutungssuche sie für hinreichend nah an der Frage hält, sonst weiter unten. Angezeigt wird nur die
  Trefferliste mit dem amtlichen Wortlaut – **keine Antwort, keine Würdigung, keine Aussage „für Ihren Fall“**. Über der Liste
  steht: „Möglicherweise passende Vorschriften. Mit Hilfe von KI ausgewählt – prüfen Sie den Text der Vorschrift.“
  **Frage:** Ist diese Auswahl von Vorschriften zu einem konkreten, vom Nutzer geschilderten Sachverhalt noch Suche
  (Rechtsinformation), oder schon eine Rechtsdienstleistung im Sinne von § 2 Abs. 1 RDG („rechtliche Prüfung des Einzelfalls“)?
  Genügen der Hinweis über der Liste und die Kennzeichnung als KI, oder sind weitere Vorkehrungen nötig (z. B. kein Hinweis
  auf die eigene Lage, andere Formulierung, nur bei abstrakten Fragen)? Ändert sich die Antwort, wenn die Funktion
  kostenlos bleibt?

**Für Stufe C (kostenpflichtige Pakete; Bezahlung zunächst nur im Testmodus, kein echtes Zahlungskonto):**
- E4. **Konto per E-Mail** (geplant): Anmeldung nur mit E-Mail-Adresse (Link zum Anmelden), gespeichert: E-Mail, Guthaben,
  Käufe; keine Fragen und Antworten. Rechtsgrundlage, Speicherdauer, Löschung des Kontos?
- E5. **Pakete digitaler Leistungen** (z. B. 5 Antworten): Widerrufsrecht bei digitalen Inhalten/Dienstleistungen (§ 356 Abs. 5
  BGB, ausdrückliche Zustimmung und Bestätigung), Knopf „zahlungspflichtig bestellen“ (§ 312j Abs. 3 BGB), Preisangabe
  (PAngV), Verfall nicht genutzter Antworten, Erstattung bei fehlgeschlagener Antwort – was ist nötig, welche AGB?
- E6. **Zahlungsanbieter** (Stripe oder Merchant of Record wie Paddle): Rolle im Datenschutz, Angaben in der
  Datenschutzerklärung; Rechnungen und Umsatzsteuer – an die Steuerberatung (`Fragen-Steuerberater.md`).

**Ergänzung 07.11.2026 (abends): Pakete lokal gebaut** – Konto per E-Mail-Link, Pakete, Bestellung, Zahlung nur über eine
„Testbank“ im Code (kein Zahlungskonto), Quittung, Widerruf, Konto löschen. Alle Texte (Preise, Knopf, Widerrufsbelehrung,
Häkchen) stehen in einer Datei und lassen sich nach Ihrer Prüfung ohne Programmänderung ändern. Konkrete Fragen dazu:
- E8. **Widerrufsfunktion (§ 356a BGB):** Der Knopf „Vertrag widerrufen“ steht in „Mein Konto“ direkt unter dem Guthaben,
  solange die 14-Tage-Frist läuft; danach folgen Name, Vertrag (vorausgefüllt), E-Mail für die Eingangsbestätigung
  (vorausgefüllt) und „Widerruf bestätigen“; die Eingangsbestätigung mit Datum und Uhrzeit geht per E-Mail. Ist ein Paket
  vollständig verbraucht und hatte der Kunde dem Beginn vor Fristende zugestimmt, zeigen wir den Knopf für dieses Paket nicht
  mehr (Erlöschen nach § 356 Abs. 5 Nr. 2 BGB). Genügt das („ständig verfügbar, hervorgehoben platziert“), oder muss der
  Knopf auf jeder Seite stehen? Ist das Ausblenden nach vollständigem Verbrauch zulässig?
- E9. **Häkchen vor der Bestellung:** „Ich verlange ausdrücklich, dass mit den Auskünften vor Ablauf der Widerrufsfrist
  begonnen wird. Mir ist bekannt, dass mein Widerrufsrecht mit vollständiger Vertragserfüllung erlischt.“ Ohne Häkchen ist die
  Bestellung derzeit nicht möglich. Darf das Häkchen Pflicht sein, oder müssen wir auch eine Bestellung ohne Zustimmung
  annehmen (Auskünfte erst nach 14 Tagen)? Ist die Auskunft eine Dienstleistung (§ 356 Abs. 5 BGB) oder ein digitaler
  Inhalt / eine digitale Dienstleistung mit anderen Regeln?
- E10. **Erstattung beim Widerruf:** Wir erstatten den Anteil der nicht genutzten Auskünfte (z. B. 4 von 5 → 4/5 des Preises).
  Entspricht das § 357a BGB (Wertersatz für bereits erbrachte Auskünfte), oder ist mehr oder weniger zu erstatten?
- E11. **Bestellknopf in anderen Sprachen:** Auf der russischen Seite heißt der Knopf „Заказать с обязательством оплаты
  (zahlungspflichtig bestellen)“. Genügt das § 312j Abs. 3 BGB? In welcher Sprache wird der Vertrag geschlossen?
- E12. **Nach dem Löschen des Kontos** bleiben Bestellungen und Quittungen (mit dem Namen aus einem Widerruf, ohne E-Mail)
  gespeichert. Wie lange dürfen bzw. müssen wir sie aufbewahren? Drei kostenlose Auskünfte nach der ersten Anmeldung — siehe
  B13 (§ 6 RDG).
- E13. **Widerrufsbelehrung auf der Paketseite verkürzt** (08.11.2026): Auf der Übersichtsseite der Pakete steht das
  Widerrufsrecht nur in einer Zeile („Widerrufsrecht: 14 Tage ab Vertragsschluss, Widerruf mit einem Klick in „Mein
  Konto““) mit „Mehr erfahren“ (aufklappbar, voller Text). Der **vollständige Text** steht auf der Bestellseite **vor**
  der Schaltfläche „Zahlungspflichtig bestellen“, zusammen mit dem Kästchen zum vorzeitigen Beginn (§ 356 Abs. 5 Nr. 2 BGB).
  Reicht das für Art. 246a § 1 Abs. 2, § 4 EGBGB und § 312j Abs. 2 BGB? Muss die Belehrung zusätzlich als Textform nach
  Vertragsschluss (Bestätigung per E-Mail) kommen?
- E15. **Dialog zu einem Fall statt einzelner Auskunft** (08.11.2026, Entwurf ohne Code): Wir überlegen, Rückfragen
  zu einer Auskunft zuzulassen („Fall“: Frage, Auskunft, Nachfrage 2, Nachfrage 3 … auf einer Seite, gespeichert im
  Konto). Wirkt ein solcher Dialog über den **konkreten Fall** eines Menschen stärker wie eine Rechtsdienstleistung im
  Sinne des § 2 Abs. 1 RDG („Prüfung des Einzelfalls“) als eine einzelne Auskunft? Ändert sich die Antwort auf B1, wenn
  jede Nachfrage wieder nur Vorschriften aus der Datenbank nennt und der Hinweis „Rechtsinformation, keine
  Rechtsberatung“ bleibt?
- E16. **Gespeicherte Verläufe mit besonderen Daten** (08.11.2026): In Fragen stehen oft Gesundheit, Aufenthaltsstatus,
  Strafverfahren, Schulden. Wenn wir die Verläufe im Konto speichern (Vorschlag: 3 Monate nach der letzten Frage, Löschen
  jederzeit mit einem Klick): Was verlangt die DSGVO — Art. 9 (besondere Kategorien, ausdrückliche Einwilligung?), Art. 10
  (Strafverfahren), Speicherdauer, Datenschutz-Folgenabschätzung (Art. 35), Auftragsverarbeitung mit dem KI-Anbieter
  (die Fragen gehen an die API)? Ist „nicht speichern, nur auf dem Gerät“ die sicherere Variante?
- E17. **Gelöschte Daten in Datensicherungen** (08.11.2026): Gelöschtes (Konto, Fälle) ist sofort von der Website
  entfernt, bleibt aber bis zu 35 Tage in verschlüsselten Sicherungen (Server 8 Tage; extern restic 7 täglich, 4
  wöchentlich). Wiederhergestellt wird nur die ganze Website nach einem Ausfall. Reicht das für Art. 17 DSGVO, und reicht der
  Hinweis in der Datenschutzerklärung (Abschnitt 9)?
- E18. **Stichprobe der Prüffragen** (08.11.2026): Die erwarteten Vorschriften zu Testfragen (z. B. Fragen von Bekannten
  des Betreibers) legt nicht ein Jurist fest, sondern Claude Code (KI) — vor dem Lauf des Modells, in einem eigenen Commit.
  Bitte prüfen Sie eine **Stichprobe** (z. B. 10 Fragen): Sind die erwarteten Vorschriften richtig und vollständig? Die
  Liste: `tools/GesetzPortal.Eval/data/` und `tests/GesetzPortal.Tests/Search/`.
- E19. **Hash der E-Mail-Adresse gegen Mehrfachbezug** (08.11.2026): Die kostenlosen Auskünfte (3 je neuem Konto) sollen
  nur einmal je Adresse gelten. Dafür speichern wir einen SHA-256-Hash der vereinheitlichten Adresse (Kleinbuchstaben, ohne
  „+Zusatz“, bei Gmail ohne Punkte) — nicht die Adresse selbst; er bleibt auch nach dem Löschen des Kontos. Ist das ein
  personenbezogenes Datum (pseudonym, da Adressen durchprobiert werden können)? Rechtsgrundlage (berechtigtes Interesse,
  Art. 6 Abs. 1 lit. f DSGVO)? Welche Speicherdauer ist angemessen (Vorschlag: 12 Monate oder solange das kostenlose Angebot
  besteht)? Reicht der Hinweis in der Datenschutzerklärung?
- E20. **Themenseite „Asyl“ zuerst vollständig prüfen** (08.11.2026, Wunsch des Betreibers): Die Seite ist am riskantesten –
  eine falsche Frist kann einen Menschen die Abschiebung kosten. Seit der GEAS-Reform (AsylG in der Fassung ab 31.10.2026)
  sind Fristen und Verweise neu geregelt (§ 36, § 61, § 74, § 75 AsylG; Verordnungen (EU) 2024/1348 und 2024/1351). Bitte
  prüfen Sie die Seite vollständig vor allen anderen Themen; auf der Website ist sie ausgeschaltet. Offene Stelle: Wir
  schreiben derzeit „Eilantrag gegen die Abschiebungsandrohung – innerhalb einer Woche“; nach § 74 Abs. 1 AsylG läuft die
  Klagefrist zwei Wochen ab Zustellung, eine Woche nur in den Fällen des § 34a Abs. 3 und des Art. 67 Abs. 7 lit. a VO
  2024/1348 (Ablehnung u. a. als unzulässig oder (offensichtlich) unbegründet im beschleunigten Verfahren). Wie formuliert
  man das für Laien richtig und kurz?
  **Unser Vorschlag (08.11.2026, wartet auf Ihre Prüfung; noch nicht auf der Seite)** — nach dem aktuellen Text von § 74
  Abs. 1, § 36 Abs. 2, § 34a Abs. 3 und § 75 AsylG sowie Art. 67 Abs. 7, Art. 68 Abs. 3 VO (EU) 2024/1348:
  1. „Klage gegen die Entscheidung des Bundesamts – innerhalb von zwei Wochen nach Zustellung. Nur eine Woche gilt bei einer
     Überstellung in einen anderen EU-Staat und bei einer Ablehnung im beschleunigten Verfahren.“
  2. „Hält die Klage die Abschiebung nicht auf – das steht im Bescheid –, stellen Sie innerhalb einer Woche nach Bekanntgabe
     einen Eilantrag beim Verwaltungsgericht. Das gilt etwa bei einer Überstellung in einen anderen EU-Staat, bei einem
     unzulässigen Antrag und bei einer Ablehnung im beschleunigten Verfahren.“
  3. „Fehlt die Rechtsbehelfsbelehrung oder ist sie falsch, gilt eine Frist von höchstens drei Monaten (nicht ein Jahr).“
  Fragen dazu: Ist „Ablehnung im beschleunigten Verfahren“ als Kurzform für Art. 67 Abs. 7 lit. a VO 2024/1348 (Ablehnung
  als unzulässig, stillschweigend zurückgenommen, unbegründet oder offensichtlich unbegründet, wenn ein Umstand nach Art. 42
  Abs. 1 oder 3 vorliegt) vertretbar? Deckt Satz 2 die Fälle des Art. 68 Abs. 3 (u. a. Grenzverfahren, Folgeantrag)
  ausreichend ab, oder muss „etwa“ genauer werden?
- E21. **Bekanntgabefiktion bei Landesbehörden** (08.11.2026, Brief „Auskunftssperre“ an die Meldebehörde): Für Bescheide der Meldebehörde (Ausführung des BMG) gilt nach § 1 Abs. 3 VwVfG das Verwaltungsverfahrensgesetz des Landes. Gilt inzwischen in allen Ländern die Bekanntgabefiktion am vierten Tag nach Aufgabe zur Post (wie § 41 Abs. 2 VwVfG des Bundes), oder gibt es noch Länder mit drei Tagen? Dürfen wir allgemein schreiben: „in der Regel am vierten Tag; maßgeblich ist das Verwaltungsverfahrensgesetz Ihres Landes“?
- E14. **Beispiel einer Auskunft auf der Paketseite** (08.11.2026): Wir zeigen eine echte, unveränderte Auskunft der
  KI (Frage zur Mietminderung) als Beispiel, gekennzeichnet als „echte Auskunft, redaktionell nicht geprüft“. Ist das als
  Werbung zulässig (UWG, Irreführung; RDG — wirkt es wie Rechtsberatung)? Muss die Kennzeichnung anders lauten?

- E22. **Konto mit Passwort, Passkeys und Zwei-Faktor-Anmeldung** (Ergänzung 10.11.2026; ersetzt die Anmeldung per Link aus
  E4): Registrierung mit E-Mail und Passwort, Bestätigung per Link (Double-Opt-in); gespeichert werden E-Mail, Datum,
  Sprache, Passwort-Hash, Sicherheitsstempel, Fehlversuche/Sperre, freiwillig Schlüssel der Authenticator-App,
  Wiederherstellungscodes (Hash) und Passkeys (öffentlicher Schlüssel). Nicht bestätigte Registrierungen werden nach 7 Tagen
  gelöscht; nach einer Änderung der E-Mail-Adresse bleibt die bisherige Adresse 7 Tage gespeichert (Link „Das war ich
  nicht“ in der Benachrichtigung an die alte Adresse). Datenexport als JSON und Löschen selbst unter „Meine Daten“.
  Fragen: Ist Art. 6 Abs. 1 lit. b DSGVO die richtige Rechtsgrundlage? Sind die Fristen (7 Tage) in Ordnung? Muss die
  Datenschutzerklärung (Entwurf, Abschnitt 8a) ergänzt werden?
- E23. **Konto löschen mit bezahltem, nicht genutztem Guthaben** (Ergänzung 10.11.2026, Wunsch des Betreibers): Beim Löschen
  verfällt das Guthaben. Vor dem Löschen zeigen wir deutlich: Guthaben X Auskünfte, davon bezahlt und nicht genutzt Y; „Das
  Geld dafür wird beim Löschen nicht automatisch erstattet. Solange die Widerrufsfrist läuft, widerrufen Sie bitte zuerst
  den Vertrag – dann wird der nicht genutzte Teil erstattet.“ Fragen: Müssen wir nach Ablauf der Widerrufsfrist beim
  Löschen das nicht genutzte Guthaben erstatten (z. B. § 812 BGB, AGB-Kontrolle einer Verfallklausel)? Reicht der Hinweis,
  oder brauchen wir eine Regel in den AGB (Entwurf § …) bzw. eine Erstattung auf Antrag?

Steuerliche Fragen (Gewerbe, Umsatzsteuer/OSS, Kleinunternehmer) gehen an eine Steuerberaterin / einen Steuerberater:
`Fragen-Steuerberater.md`.

## 7. Anlagen
- `README-ru.md` – Kurzfassung für den Betreiber (Russisch).
- `Fragen-Steuerberater.md` – Fragen an die Steuerberatung (für später, wenn die Auskunft kostenpflichtig wird).
- Bildschirmfotos: `docs/design/` (siehe Abschnitt 4).
- Vergleich Anlage 1 EinbTestV / BAMF-PDF: `docs/eval/einbuergerungstest-katalog-2026-11-04/README.md` (Stufe C).
- Projektentscheidungen: `docs/decisions.md` (insbesondere D10, D11, D13, C2, C10, C11, T1), Kosten- und Preisvarianten:
  `docs/monetization-2026-11.md`.
