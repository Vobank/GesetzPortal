# Contributing

Thank you for looking at GesetzPortal.

**The project is being fundamentally reworked** (see the README). Until the new plan is published:

- **Issues are welcome:** a wrong or missing provision, a search that finds the wrong law, a bad translation, a page that
  breaks on your phone, an idea. Please write in English, German or Russian.
- **Small fixes are welcome** as pull requests (typos, a translation, a test for a parsing bug with a real law fragment).
- **Please ask in an issue before a larger change.** Code you touch today may be replaced soon.

## Ground rules

- **Law texts stay unchanged.** They are shown in the original German, as published on gesetze-im-internet.de. Citations
  are formatted only by `Citation` (for example `§ 535 Abs. 1 BGB`).
- **Legal information, not legal advice.** Nothing on the site may read like individual legal advice (RDG).
- **Tests first for parsing changes,** ideally on a real fragment of a law (`tests/GesetzPortal.Tests/Gii/Real/`).
- `dotnet build` with no errors and no warnings, and `dotnet test GesetzPortal.slnx` green.
- Identifiers in English; German legal terms stay German (*Absatz*, *Gliederung*). Comments in the code are mostly in
  Russian; English comments are fine.
- No secrets in commits: real keys and passwords only in environment variables.

Much of the code is written with Claude Code (an AI coding tool) and reviewed by the maintainer; AI-assisted
contributions are fine if you have read and tested what you send.

By contributing you agree that your contribution is licensed under the [AGPL-3.0](LICENSE), like the rest of the code.
