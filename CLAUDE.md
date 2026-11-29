# CLAUDE.md

Ground rules for working in this repository. API usage examples live in `README.md`, not here.

## Goal

HL7lite is a lightweight HL7 2.x parser: the legacy `Message` API plus the Fluent API in `src/Fluent/`. It is being cleaned up for a final 2.0.0 that is safe to freeze.

## Compatibility

- The public API of **1.2.0** must not break, in source or binary form. 2.0.0-rc.1 behaviour may change only to fix a bug or match the documented design.
- Any change to the public API surface (added, removed, renamed, sealed, visibility) needs explicit approval from the maintainer first.
- Deprecate with `[Obsolete]`; never remove.
- Targets: `netstandard2.0` and `net462`. Use only language and runtime features that work on both.
- No new runtime dependencies. The assembly stays strong-named; never touch `HL7lite.snk`.

## Process

- One phase of the cleanup plan per branch and PR. Keep commits small and single-purpose.
- Before fixing or refactoring, add a test that pins the current behaviour.
- Never skip, delete, or weaken a test to get a green build.
- Every behaviour change needs a test and a `CHANGELOG.md` entry.
- Do not open a PR unless asked.

## Git

- Branch names: `<type>/<short-description>`, lower-case with hyphens, e.g. `fix/escape-decoding`, `ci/analyzers`, `docs/readme-trim`. No generated or random names.
- Commit messages: conventional commits (`fix:`, `feat:`, `docs:`, `test:`, `refactor:`, `ci:`, `chore:`), imperative, one subject line of 72 characters or fewer.
- Commit as the repository maintainer, never as Claude or any other tool identity. If git is not configured with the maintainer's identity, stop and ask.
- **No AI attribution anywhere**: no `Co-Authored-By` trailers, session links, or "Generated with" lines in commits, tags, PRs, code or docs.

## Security and privacy

- Never put message content in exception messages, logs or debug output; HL7 messages carry patient data.
- No real patient data in tests or docs; use obviously synthetic values.
- Every index that comes from input (paths, repetitions, segments) must be bounded.
- Values written into a message must be encoded unless the API is explicitly a raw one.

## Code

- Polymorphism uses `virtual`/`override`, never `new` to hide a member.
- All parsing and formatting uses `CultureInfo.InvariantCulture` and ordinal string comparison.
- No `catch` that swallows silently; when wrapping, keep the original as `InnerException`.
- No static mutable state without thread safety.
- Fix the cause of an analyzer warning; do not suppress it without a written reason.
- Indexing: HL7 elements are 1-based (fields, components, subcomponents, repetitions); LINQ-style collections are 0-based.
- Fluent design: accessors return empty values instead of throwing on missing data; `Set()` encodes delimiters; `SetRaw()` validates them; `.Raw` is wire format, `.ToString()` is display format.

## Quality gates

- Warnings are errors. Analyzer rules are in `src/analyzers.globalconfig`; `src/analyzers.ratchet.globalconfig` lists rules with existing violations and may only shrink.
- A habit hook (`.claude/hooks/habit-hook.py`) checks the changed lines of every edited library file against the strict rule set and returns guidance per smell. Act on the guidance; do not silence the rule.
- CI also enforces a coverage threshold, the public API baseline (`HL7lite.Test/PublicApi.approved.txt`) and binary compatibility with the 1.2.0 package.

## Documentation

- XML docs: a one-line summary; parameters only when non-obvious; no long examples.
- Examples belong in `README.md` or `docs/`, and every example must compile against the current API.

## Tests

- All tests live in `HL7lite.Test/`, namespace `HL7lite.Test.*`, class names ending in `Tests`. Standalone test files outside the project are not discovered.
- Tests must not depend on the current time, culture, line endings of the checkout, or shared static state.

## Commands

```bash
dotnet restore
dotnet build --configuration Release
dotnet test
dotnet test --filter "FullyQualifiedName~TestClassName.TestMethodName"
dotnet test --collect:"XPlat Code Coverage" --results-directory ./coverage
dotnet pack src/HL7lite.csproj --configuration Release
```
