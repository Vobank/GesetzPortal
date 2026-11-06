# GesetzPortal – Kurzbeschreibung für die Anfrage an eine Rechtsanwältin / einen Rechtsanwalt

Stand: 6. November 2026. Erstellt von Claude Code (KI-Assistent des Betreibers) **nur aus dem Quellcode und der
Projektdokumentation** – Tatsachen, keine rechtlichen Bewertungen. Ausführlich mit allen Fragen:
`Rechtsfragen-GesetzPortal.md` (Anlage).

## Was die Website ist und für wen

- **Informationsangebot zum Bundesrecht der Bundesrepublik Deutschland**: 6 143 Gesetze und Verordnungen aus der
  amtlichen Quelle gesetze-im-internet.de (unverändert, nur auf Deutsch), dazu 8 Rechtsakte der EU zum Asylrecht von
  EUR-Lex. Arbeitstitel „GesetzPortal“; Name und Domain sind noch offen.
- **Für wen:** Menschen in Deutschland und weltweit, auch ohne Deutsch- und Rechtskenntnisse – besonders Zugewanderte.
  Oberfläche in 12 Sprachen vorbereitet; im Betrieb zunächst sichtbar: **Deutsch und Russisch**.
- **Positionierung:** Rechtsinformation, **keine Rechtsberatung**. Der Betreiber ist eine Privatperson, kein Jurist.
- **Stand:** Die Website läuft **nur lokal** auf dem Rechner des Betreibers; sie ist nicht öffentlich. Hosting ist noch
  nicht gewählt (Anbieter mit Rechenzentrum in der EU).

## Drei Stufen des Starts (Entscheidung des Betreibers)

- **Stufe A – kostenloses Nachschlagewerk:** Gesetze lesen, Suche nach passenden Vorschriften, Glossar deutscher
  Rechtsbegriffe, maschinell übersetzte Überschriften, einfache Themenseiten (fertig, im Betrieb noch ausgeschaltet – siehe
  unten). Ohne Registrierung. **Dafür wird Ihre Prüfung zuerst gebraucht.**
- **Stufe B – automatische Antworten** auf Fragen mit Verweisen auf Vorschriften – erst nach Ihrer Prüfung zu RDG (auch
  § 6 RDG) und DSGVO.
- **Stufe C – kostenpflichtige Pakete** solcher Antworten – erst nach einer **schriftlichen** Stellungnahme zum RDG.

(In der ausführlichen Fragenliste `Rechtsfragen-GesetzPortal.md` hat der geplante Lernbereich ebenfalls den Buchstaben
„Stufe C“ und die Gerichtsentscheidungen „Stufe D“; gemeint sind dort Themenblöcke der Fragen, nicht diese Startstufen.)

## Welche Daten von Nutzern verarbeitet werden (Stufe A)

- **Suche:** Die Frage wird per Formular gesendet, steht nicht in der Adresse und nicht in der Datenbank; der Server hält
  sie nur im Arbeitsspeicher (höchstens 6 Stunden). Die Suche nach Bedeutung rechnet auf dem eigenen Server – keine
  Übermittlung an Dritte.
- **„Fehler melden“:** Text des Nutzers, Adresse der Seite, Datum – ohne IP, Name, E-Mail; Löschung nach 6 Monaten.
- **Cookies:** gewählte Sprache und ein geschlossener Hinweis (je 1 Jahr, nur nach Klick); Formularschutz (Sitzung).
- **Keine** Konten, keine Zahlungen, keine Analyse- oder Werbe-Tracker, keine externen Schriften oder Skripte.
- Technische Protokolle des Servers: geplant 7 Tage, ohne Suchtext.

## Wo KI eingesetzt wird – und was ausgeschaltet ist

- **Im Betrieb sichtbar (Stufe A):** automatisch übersetzte **Überschriften** der Vorschriften und Gesetzesnamen
  (gekennzeichnet als „automatische Übersetzung“; Gesetzestexte selbst bleiben deutsch und unverändert) und das
  **Glossar** (Erklärungen mit Hilfe von KI vorbereitet, gekennzeichnet). Übersetzt wurde über die Anthropic-API – nur
  Gesetzestexte, keine Nutzerdaten.
- **Im Betrieb ausgeschaltet** (Einstellungen, durch Tests abgesichert):
  - die automatische **Antwort auf Fragen** (Stufe B/C) – Sprachmodell, vorgesehen Claude über die Anthropic-API (USA);
  - das **Umschreiben der Suchfrage** durch ein Sprachmodell (würde jeden Suchtext an Anthropic senden);
  - **Themenseiten** (gehören zu Stufe A; Texte mit Hilfe von KI vorbereitet, mit Verweisen auf Vorschriften) – nur lokal,
    bis Sie die Abgrenzung zur Rechtsdienstleistung geprüft haben;
  - **Vorbereitung auf den Einbürgerungstest** (KI-Erläuterungen) und **Ratgeber zu Behördenbriefen** – nur lokal, bis
    Betreiber und Anwalt sie geprüft haben.
- **Nutzerfragen gehen derzeit an keinen KI-Anbieter.**

## Was die Website nicht tut

- Sie prüft **keinen Einzelfall** und gibt keine Empfehlung, was jemand in seiner Sache tun soll.
- Sie ändert die Gesetzestexte nicht und übersetzt sie nicht (nur Überschriften und Oberfläche).
- Sie erfindet keine Vorschriften: Jeder Verweis in einer künftigen Antwort wird von einem Programm gegen die Datenbank
  geprüft; ohne Grundlage sagt die Website das offen.
- Sie vermittelt keine Anwälte und hat keine Partner; Beratungsstellen werden nur genannt.
- Sie verkauft heute nichts und verlangt keine Anmeldung.

## Anlagen

- `Rechtsfragen-GesetzPortal.md` – Sachstand und alle Fragen (Stufen A–D; **zuerst Stufe A**).
- `Impressum-Entwurf.de.md`, `Datenschutz-Entwurf.de.md` – Entwürfe nach dem tatsächlichen Stand.
