# Third-party material

The code of GesetzPortal is licensed under the GNU Affero General Public License v3.0 ([`LICENSE`](LICENSE)). The
material below comes from other sources and keeps its own terms. Where a legal question is still open, it says so: none of
this has been reviewed by a lawyer yet.

## German federal law

- **Source:** [gesetze-im-internet.de](https://www.gesetze-im-internet.de), published by the Federal Ministry of Justice
  and the Federal Office of Justice. The importer downloads the official XML at run time; the repository itself holds only
  short real fragments for tests (`tests/GesetzPortal.Tests/Gii/Real/`) and derived data such as translated headings
  (`data/title-translations.jsonl.gz`).
- **Status:** laws and ordinances are official works without copyright protection under § 5 (1) of the German Copyright
  Act (*amtliche Werke*, § 5 Abs. 1 UrhG). Open question Q11 in [`docs/decisions.md`](docs/decisions.md): not yet
  confirmed by a lawyer.
- The site shows the German text unchanged and names its source and the date of the last update on every provision.
  Translated headings are machine translations, marked on the site as unreviewed; the German text is authoritative.

## EU legal acts

- **Source:** [EUR-Lex](https://eur-lex.europa.eu), © European Union. Only the acts listed in
  [`data/eu-acts.json`](data/eu-acts.json) (the 2024 EU asylum and migration pact) are imported, in their consolidated
  versions.
- **Terms:** reuse of EUR-Lex documents is authorised provided the source is acknowledged (Commission Decision
  2011/833/EU). Only the official journal texts are authentic.

## Einbürgerungstest catalogue

- **Source:** the official catalogue of questions for the German citizenship test (*Gesamtfragenkatalog zum Test
  „Leben in Deutschland" und zum Einbürgerungstest*), Federal Office for Migration and Refugees (BAMF).
- **In this repository:** the question and answer texts in
  [`src/GesetzPortal.Infrastructure/Learning/einbuergerungstest.json`](src/GesetzPortal.Infrastructure/Learning/einbuergerungstest.json),
  with the BAMF wording kept unchanged. The pictures of the catalogue are **not** included; the file holds short text
  descriptions in their place. The explanations next to the questions were written for this project with AI help, and the
  site marks the section as not an official BAMF offer.
- **Status:** whether the catalogue may be reused this way is an open question for a lawyer ("Stufe C" in
  [`docs/legal/Rechtsfragen-GesetzPortal.md`](docs/legal/Rechtsfragen-GesetzPortal.md)).

## Fonts

**GP Sans** and **GP Serif** in `src/GesetzPortal.Web/wwwroot/fonts/` are modified versions of **Source Sans 3** and
**Source Serif 4** by Adobe, licensed under the SIL Open Font License 1.1 (full texts next to the fonts:
[`LICENSE-SourceSans3.md`](src/GesetzPortal.Web/wwwroot/fonts/LICENSE-SourceSans3.md),
[`LICENSE-SourceSerif4.md`](src/GesetzPortal.Web/wwwroot/fonts/LICENSE-SourceSerif4.md)). They were reduced to the
characters of the site's languages and renamed, because the license reserves the name "Source" for the original fonts.

## Common passwords list

[`src/GesetzPortal.Infrastructure/Accounts/common-passwords.txt`](src/GesetzPortal.Infrastructure/Accounts/common-passwords.txt)
is derived from `Passwords/Common-Credentials/100k-most-used-passwords-NCSC.txt` in
[SecLists](https://github.com/danielmiessler/SecLists) (only entries of 10 or more characters, lower-cased, without
duplicates). SecLists is licensed under the MIT License:

```
MIT License

Copyright (c) 2018 Daniel Miessler

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Libraries

NuGet packages (ASP.NET Core, EF Core, Npgsql, Pgvector, MailKit, QRCoder and others) and Docker images (PostgreSQL with
pgvector, Ollama, Mailpit, Caddy) are not part of this repository. They are downloaded at build or run time, and each
comes with its own license.
