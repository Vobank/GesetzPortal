# GesetzPortal – Fragen an die Steuerberatung

Stand: 3. November 2026. Erstellt von Claude Code (KI-Assistent des Betreibers). **Nur Tatsachen und Fragen, keine
steuerlichen Bewertungen.** Aktuell: **für später** – relevant, sobald die kostenpflichtige Auskunft startet.

## Sachverhalt

- Betreiber: Privatperson mit Wohnsitz in Deutschland; bisher keine gewerbliche Tätigkeit für diese Website.
- Website mit Bundesrecht: Lesen und Suche **kostenlos**. Geplant: **kostenpflichtige „Auskunft“** – eine automatisch
  (mit einem KI-Sprachmodell) erstellte Antwort auf eine Rechtsfrage, verkauft in **Paketen** (z. B. mehrere Antworten);
  Preise noch offen. Bezahlung: Stripe (eigener Verkauf) oder ein Merchant of Record (z. B. Paddle) – noch offen.
- Kunden: **Verbraucher** in Deutschland, in anderen EU-Staaten und außerhalb der EU (Oberfläche in mehreren Sprachen).
- Kosten: Server (Hosting in der EU), KI-Schnittstelle (Anthropic, Vertragspartner für den EWR: Anthropic Ireland,
  Limited), Domain, später ggf. Rechtsberatung.
- Einnahmen am Anfang voraussichtlich gering; genaue Erwartungen: `docs/monetization-2026-11.md`.

## Fragen

1. **Gewerbe:** Muss für den Verkauf der Auskunftspakete ein Gewerbe angemeldet werden (oder freiberuflich / sonstige
   Tätigkeit)? Ab wann – schon bei kleinen Einnahmen?
2. **Kleinunternehmerregelung (§ 19 UStG):** Kommt sie in Frage, und was bedeutet sie für Verkäufe an Verbraucher in
   anderen EU-Staaten?
3. **Umsatzsteuer auf elektronische Dienstleistungen an Verbraucher in anderen EU-Staaten:** Ist die Auskunft eine
   elektronisch erbrachte Dienstleistung? Ab wann gilt die Steuer des Landes des Kunden, und brauchen wir das
   **OSS-Verfahren** (One-Stop-Shop)? Wie ist der Wohnsitz des Kunden nachzuweisen?
4. **Kunden außerhalb der EU** (z. B. Ukraine, Türkei, Schweiz, UK): Was ist umsatzsteuerlich zu beachten?
5. **Merchant of Record oder eigener Verkauf über Stripe:** Wie unterscheiden sich Umsatzsteuer, Rechnungen und
   Buchhaltung? Was wäre für den Anfang einfacher?
6. **Einkommensteuer:** Einnahmen-Überschuss-Rechnung? Welche Kosten sind absetzbar (Server, KI-Schnittstelle in USD aus
   Irland – Reverse-Charge?, Domain, Rechtsberatung)?
7. **Rechnungen:** Was müssen Rechnungen oder Belege für Verbraucher enthalten, auch in anderen Sprachen?
8. **Quittung (Ergänzung 07.11.2026):** Lokal gebaut ist eine Quittung mit fortlaufender Nummer, Datum, Verkäufer
   ([Name], [Anschrift]), Paket, Nettobetrag, 19 % MwSt. und Gesamtbetrag, abrufbar im Konto. Reicht das als
   Kleinbetragsrechnung (§ 33 UStDV, bis 250 €)? Was ändert sich bei der Kleinunternehmerregelung (dann ohne MwSt.-Ausweis)?
   Wie lange sind die Bestellungen aufzubewahren (§ 147 AO), auch wenn der Kunde sein Konto löscht?
9. **Aufbewahrung nach Kontolöschung (Ergänzung 08.11.2026):** Löscht ein Kunde sein Konto, löschen wir sofort E-Mail-Adresse,
   Anmeldelinks und gespeicherte Fragen. Für die Buchhaltung bleiben: Bestellung (Paket, Betrag, Datum, Zahlungsreferenz),
   Quittung mit Nummer und – nach einem Widerruf – der im Widerrufsformular angegebene **Name** und die Erstattung. Welche
   dieser Angaben müssen wir aufbewahren, und wie lange genau (6 oder 8/10 Jahre nach § 147 Abs. 3 AO; Beginn der Frist)?
   Dürfen wir den Namen früher löschen oder durch eine Nummer ersetzen, wenn Quittung und Zahlung erhalten bleiben? Danach
   möchten wir automatisch löschen; das wird in der Datenschutzerklärung beschrieben.
