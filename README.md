# GesetzPortal

**German federal law, readable and searchable in your language.** Describe your situation in your own words and the
site shows the provisions that apply, with the official German text and a link to the source.

[![build](https://github.com/Vobank/GesetzPortal/actions/workflows/build.yml/badge.svg)](https://github.com/Vobank/GesetzPortal/actions/workflows/build.yml)
[![License: AGPL-3.0](https://img.shields.io/badge/license-AGPL--3.0-blue.svg)](LICENSE)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4.svg)
![Status: being rebuilt](https://img.shields.io/badge/status-being%20rebuilt-orange.svg)

English · [Русский](README.ru.md)

> [!IMPORTANT]
> **This project is being fundamentally reworked.** What you see here is a working prototype. Large parts of it will be
> rebuilt and finished: expect big changes to the structure, the design and the features, possibly even the name
> ("GesetzPortal" is a working title). The plan for the rework is still being written, so nothing below is final.
> Until then, issues and ideas are welcome; large pull requests are not, because the code they touch may soon be gone.

<p align="center">
  <img src="docs/readme/home-de.png" alt="GesetzPortal start page in German: a search field that takes a situation in plain words, with example questions below" width="49%">
  <img src="docs/readme/norm-bgb-573-de.png" alt="Reading § 573 BGB (ordinary notice by the landlord): breadcrumb path, paragraph numbers and the official text" width="49%">
</p>

## What it does

- **Read the law.** All 6,143 federal laws and ordinances from [gesetze-im-internet.de](https://www.gesetze-im-internet.de),
  with the structure of each law, paragraph numbers, and cross-references turned into links (`§ 535 Abs. 1 BGB` opens that
  provision). The law texts always stay in the original German.
- **Search the way people ask.** Hybrid search: full text (PostgreSQL) plus meaning (vector search with pgvector and the
  bge-m3 embedding model), a synonym dictionary, and a "weight" for laws that many other laws refer to. A question like
  *"My landlord raised the rent, is that allowed?"* finds the rent-increase provisions of the BGB.
- **Twelve interface languages:** German, English, Russian, Ukrainian, Turkish, Polish, Romanian, Italian, Spanish,
  French, Portuguese, Croatian. Nine of them are machine translations that no person has reviewed yet, and the site says so.
- **Glossary** of German legal terms with explanations, and **topic pages** for everyday situations: housing, work,
  Jobcenter, residence, asylum, letters from authorities, fines and courts, taxes and child benefit, family, children.
- **Learning:** preparation for the *Einbürgerungstest* (the German citizenship test, 460 questions of the official BAMF
  catalogue) and explanations of typical letters from German authorities.
- **Answers with checked citations (switched off).** The consultation module answers a question only from provisions it
  found in the database, and code checks every citation in the answer; an answer with an invented provision is not shown.
  It stays off on the public site until a lawyer has confirmed that it is compatible with the German Legal Services Act
  (RDG).
- **Accounts (switched off).** Registration with e-mail confirmation, passkeys, optional two-factor sign-in, and
  "download / delete my data" (GDPR). Built and tested locally, not enabled on any server.

Reading, search and the glossary are the free core. Topics, learning, letters, consultation and accounts are built but
switched off on the public server for now (settings in `appsettings.Production.json`).

GesetzPortal provides **legal information, not legal advice** (*keine Rechtsberatung*). It is an independent project and
is not affiliated with any German authority.

## Tech stack

| Part | Technology |
|---|---|
| Web | ASP.NET Core and Blazor on .NET 10, server-side rendering (good for search engines) |
| Database | PostgreSQL 17 with pgvector (HNSW index) and pg_trgm, EF Core with Npgsql |
| Search by meaning | bge-m3 embeddings through [Ollama](https://ollama.com), locally or on a GPU |
| Consultation | pluggable language model (local through Ollama, or the Anthropic API); citation checker in code |
| Import | background worker that parses the official XML of gesetze-im-internet.de and EUR-Lex acts, weekly updates |
| Tests | xUnit (about 400 test methods), Playwright end-to-end checks at phone width, light and dark theme |
| Deployment | Docker Compose behind Caddy (automatic HTTPS), backups and restore checks |

```
src/GesetzPortal.Web             the site (Blazor, 12 languages)
src/GesetzPortal.Core            domain model: laws, structure, provisions, versions, citations; no external dependencies
src/GesetzPortal.Infrastructure  database, import parsers, search, glossary, learning content
src/GesetzPortal.Ai              consultation, query rewriting, citation checking
src/GesetzPortal.Importer        background import service
tools/GesetzPortal.Eval          evaluation runs for search and consultation
tests/GesetzPortal.Tests         unit, integration and end-to-end tests
deploy/                          production Docker files, Caddy, backup scripts
docs/                            roadmap, decisions, known issues, evaluations, design notes (mostly in Russian)
```

## Run it locally

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Docker](https://www.docker.com/). The commands are
written for PowerShell on Windows, where the project is developed; `dotnet` and `docker` work the same on macOS and Linux.

```powershell
git clone https://github.com/Vobank/GesetzPortal.git
cd GesetzPortal
docker compose up -d                                     # PostgreSQL + pgvector, Ollama, Mailpit
docker exec gesetzportal-ollama ollama pull bge-m3       # embedding model, once (~1.2 GB)
powershell -ExecutionPolicy Bypass -File .\db-migrate.ps1 # create the database schema
dotnet run --project src\GesetzPortal.Importer           # import the 22 core laws
dotnet run --project src\GesetzPortal.Web                # http://localhost:5161
```

All laws instead of the core: `dotnet run --project src\GesetzPortal.Importer -- --Import:Mode=All` (about 6,100 laws,
roughly an hour, plus the vectors). Tests: `dotnet test GesetzPortal.slnx`. The database password in
`docker-compose.yml` and `appsettings.Development.json` is a local development placeholder; production reads its secrets
from environment variables (`deploy/production.env.example`).

## How it is built

The code is written with [Claude Code](https://claude.com/claude-code), Anthropic's AI coding tool, working step by step
under the owner's direction: every step is built, tested and committed on its own, and every decision is written down
with its reasons in [`docs/decisions.md`](docs/decisions.md). The roadmap is in [`docs/roadmap.md`](docs/roadmap.md) and the
known limits in [`docs/known-issues.md`](docs/known-issues.md). These documents are in Russian.

## Sources and licenses

Copyright (C) 2026 Volodymyr Babaikin. The code is licensed under the
[GNU Affero General Public License v3.0](LICENSE). If you run a modified version of
GesetzPortal as a public website, you must offer its source code to the people who use it.

The project also contains material from other sources, under their own terms; see
[`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md). In short: German laws are official works without copyright
(§ 5 UrhG), EU legal acts come from EUR-Lex (© European Union), the fonts are under the SIL Open Font License, and the
list of common passwords comes from SecLists (MIT).

## Security

Please do not report security problems in public issues. See [`SECURITY.md`](SECURITY.md).

---

Made by [Vobank](https://github.com/Vobank) with help from Claude.
