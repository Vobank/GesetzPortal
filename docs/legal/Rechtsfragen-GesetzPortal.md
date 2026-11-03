# GesetzPortal – Sachstand und Fragen für die rechtliche Prüfung

Stand: 3. November 2026. Erstellt von Claude Code (KI-Assistent des Betreibers) auf Grundlage des Quellcodes und der
Projektdokumentation. **Dieses Dokument enthält nur Tatsachen über die Website und Fragen – keine rechtlichen
Bewertungen.** Arbeitstitel der Website: „GesetzPortal“ (Name und Domain noch offen).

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
   vorläufig vorgesehen: **Claude Opus 5.5 der Anthropic PBC (USA) über die Anthropic-API** – endgültige Entscheidung
   offen. Für das Umschreiben der Suchanfrage (siehe 5.2) ist im Betrieb **Claude Haiku (Anthropic, USA)** vorgesehen.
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
- Die Frage wird per **GET in der Adresse** übertragen (`/ru/suche?q=…`). Sie steht damit im Browserverlauf des Nutzers
  und kann in Zugriffsprotokollen des Webservers oder Hosters stehen (noch nicht festgelegt). Die Anwendung selbst
  schreibt den Suchtext nicht in ihr Protokoll.
- Für die Suche nach Bedeutung wird die Frage auf dem **eigenen Server** in Zahlen umgerechnet (Modell bge-m3, lokal) –
  ohne Übermittlung an Dritte.
- **Umschreiben der Frage** in deutsche Rechtsbegriffe durch ein Sprachmodell: in der Entwicklung lokal; im Betrieb
  vorgesehen **Anthropic (USA)** – dann geht **jeder Suchtext** an Anthropic. Die Anwendung hält die letzten bis zu
  2 000 Fragen mit Umschreibung im Arbeitsspeicher (bis zum Neustart), nicht in der Datenbank.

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
- Welche Aufbewahrung, Nutzung zum Training und Auftragsverarbeitung bei Anthropic gelten, ist **noch nicht geprüft**
  (kein Vertrag geschlossen; API-Schlüssel noch nicht im Einsatz).

### 5.3 Cookies, Speicher, Dritte
| Cookie | Zweck | Gesetzt wann | Dauer |
|---|---|---|---|
| `gp_lang` | gewählte Sprache | nur nach Klick auf eine Sprache im Sprachwähler | 1 Jahr |
| `gp_lang_hint` | Hinweis „Diese Seite gibt es auch auf …“ ausgeblendet | nur nach Schließen des Hinweises | 1 Jahr |
| `.AspNetCore.Antiforgery.*` | Schutz von Formularen (CSRF), vom Framework ASP.NET Core | **beim Aufruf jeder Seite** (geprüft 03.11.2026 lokal; HttpOnly, SameSite=Strict) | Sitzung |

- Die Sprache wird beim ersten Besuch aus der Browsereinstellung (Accept-Language) gewählt; nichts wird gespeichert.
- **Keine Analyse- oder Werbe-Tracker**, keine Einbindung von Google Fonts (Schriften liegen auf dem eigenen Server),
  keine externen Skripte außer dem eigenen.
- **Übersetzung von Überschriften** (Gesetzestexte, keine personenbezogenen Daten) über die Anthropic-API (USA), einmalig
  und beim täglichen Import für neue Überschriften.

## 6. Fragen an Sie

**Rechtsdienstleistungsgesetz (RDG)**
1. Ist die automatisch erstellte „Auskunft“ (Abschnitt 3) eine Rechtsdienstleistung nach § 2 RDG – kostenlos und
   kostenpflichtig? Wenn ja: unter welchen Voraussetzungen ist das Angebot zulässig, und was müsste sich ändern?
2. Dürfen wir für diese Auskünfte Geld nehmen (Pakete)? Ändert ein Preis die Bewertung?
3. Ändert das Qualitätsziel „Niveau einer Juristin / eines Juristen“ etwas an der Bewertung – auch wenn es nur intern ist?
4. Sind die Bestandteile „So habe ich Ihre Frage verstanden“, „Ergebnis“, „Frist“ und „Wo Sie Hilfe bekommen“ unbedenklich?

**Formulierungen und Werbung**
5. Reichen die Hinweise in Abschnitt 4? Welche Formulierungen sollten geändert oder ergänzt werden – auch für die
   russische und weitere Sprachfassungen?
6. Was dürfen wir in Werbung und auf der Startseite sagen (z. B. „Jeden Verweis prüft ein Programm“, „auf Ihrer Sprache“,
   „Gesetze verständlich“) – UWG, irreführende Werbung?
7. Dürfen die Hilfestellen (Mieterverein, VdK, Caritas usw.) ohne deren Zustimmung namentlich genannt werden?

**Datenschutz (DSGVO, TDDDG)**
8. Übermittlung der Fragen (mit möglichen Gesundheits-, Aufenthalts- und Strafdaten) an Anthropic in den USA: Was ist
   nötig (Rechtsgrundlage, Einwilligung, Auftragsverarbeitungsvertrag, Data Privacy Framework / Standardvertragsklauseln,
   Datenschutz-Folgenabschätzung)? Müssen wir Nutzer vor dem Absenden warnen, keine persönlichen Daten zu schreiben?
9. Suchtext in der Adresse (GET) und Umschreiben der Suche über Anthropic: zulässig, oder sollten wir das ändern?
10. Sind die drei Cookies ohne Einwilligung zulässig (TDDDG § 25)? Brauchen wir ein Cookie-Banner?
11. Was muss in die Datenschutzerklärung (Hosting, Protokolle, Anthropic, Zahlungsanbieter)?
12. Speicherdauer der IP-Adresse (10 Minuten im Arbeitsspeicher) und der Zugriffsprotokolle des Hosters – was ist angemessen?

**KI-Verordnung (EU AI Act)**
13. Welche Pflichten haben wir als Betreiber/Anbieter dieses Systems (Transparenz, Kennzeichnung KI-generierter Inhalte,
    Art. 50)? Reicht der Hinweis unter jeder Auskunft? Sind maschinell übersetzte Überschriften zu kennzeichnen?

**Impressum, Bedingungen, Bezahlung**
14. Impressum nach § 5 DDG: Was genau muss der Betreiber (Privatperson) angeben?
15. Nutzungsbedingungen (AGB): Haftung für fehlerhafte Auskünfte, Ausschlüsse, anwendbares Recht für Nutzer im Ausland.
16. Widerrufsrecht bei digitalen Leistungen (Pakete), Preisangaben (PAngV), Gestaltung des Bestellknopfs (§ 312j BGB).
17. **Ehrliche Absage:** Soll eine Auskunft vom Paket abgezogen werden, wenn die Website ehrlich sagt „keine Grundlage
    in den Gesetzen“ oder „Antwort nicht zuverlässig“ (erfundene Vorschrift)? Was ist zulässig und fair?
18. Gibt es Pflichten, weil sich das Angebot an Menschen in anderen Ländern und in anderen Sprachen richtet?

**Inhalte**
19. Dürfen die Texte von gesetze-im-internet.de so übernommen und angezeigt werden (amtliche Werke, § 5 UrhG)?
20. Glossar, Themenseiten und übersetzte Überschriften: Prüfen Sie bitte Stichproben oder sagen Sie, wer prüfen sollte.

## 7. Anlagen
- `README-ru.md` – Kurzfassung für den Betreiber (Russisch).
- Bildschirmfotos: `docs/design/` (siehe Abschnitt 4).
- Projektentscheidungen: `docs/decisions.md` (insbesondere D10, D11, D13, C2, C10, C11, T1), Kosten- und Preisvarianten:
  `docs/monetization-2026-11.md`.
