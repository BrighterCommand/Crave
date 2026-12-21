# Documentation

> **Stub from Crave.** This file is part of the `.agent_instructions` contract: Crave's skills
> read it for this project's own rules. Crave created it because the project had none. Text between
> `crave:begin` and `crave:end` markers is Crave's: Crave updates it on install, and the project
> check fails if it is edited. Everything else is the project's, and Crave never touches it. Answer
> the questions under each heading, then delete them and this note. Keep the headings: skills cite
> them by name.

## API Documentation

- Which members need documentation comments, and in what format?

## Comments in Code

`/refactor:tidy-comments`, `/spec:review` and `/bugfix:test` check code against this section.

<!-- crave:begin comments-in-code -->
Where a comment may go depends on what it is attached to.

| Where | What is allowed |
|---|---|
| Public and protected members of public types | `///` XML documentation, as *API Documentation* says. |
| Internal or private types and members | No XML documentation. Where a method is complex to understand, or guards against a common trap, a `//` or `/* */` comment **immediately before the signature** saying what it does or which trap it guards against. Otherwise nothing. |
| Inside a method body | **No comments, as a rule.** |

- Express intent with code, not comments, inside a method body. If a block needs a comment to be
  understood, Extract Method: give the block a name that says what it does, and, if the name is not
  enough, put the comment above the new method's signature.
  - The same goes for the smaller refactorings: Extract Variable for a condition that needs
    explaining, a named constant for a magic literal, a rename for a variable whose name needs a
    comment.
  - A comment that warns about a trap ("must be called before…", "can be null when…", "do not
    reorder…") often hides a refactoring that removes the trap: make the order impossible to get
    wrong, make the type say it can be null, or guard it with an assertion.
- The exceptions inside a method body are:
  - `//Arrange`, `//Act`, `//Assert` in tests.
  - The reason on an analyser suppression (`#pragma warning disable`, `// ReSharper disable`), on
    the same or the preceding line.
  - A single line marking a trap that cannot be extracted, such as a workaround for a bug in a
    third-party library at one call site. This is rare; reach for extraction first.
- Every comment, wherever it sits:
  - Explains the code as it now stands. It does not narrate *what* the code does, restate the code,
    or describe the change relative to how the code used to be.
  - Is not a note to a reviewer. The fix, the alternatives considered, the previous behaviour and
    the history of a change are reviewer-facing rationale; they belong in the ADR or the commit
    message.
  - Carries no links or references to issues, PRs or specs (`#4089`, `Spec 0027`). The
    traceability lives in git history and the ADR. Referring to an ADR by number, where the
    decision explains the code, is fine.
  - Is concise. Prefer one tight line over a paragraph.
- Delete commented-out code. Git remembers it.
- `/refactor:tidy-comments` brings existing code into line with these rules.
<!-- crave:end comments-in-code -->

*What this project adds:* any further exceptions or stricter rules, with examples from this code
base. If none, delete this line.

## Architecture Decision Records

`/adr` and `/spec:design` write ADRs to this section's rules; `/spec:review` grades them against
it. The frontmatter is defined in `adr_frontmatter.md`.

- When is a decision significant enough for an ADR?
- Where do ADRs live (Crave's skills assume `docs/adr/`), and how are they numbered and named?

### ADR structure

- Which headings does every ADR use, in which order, and what does each hold?

### Diagrams in ADRs

- Which diagram format do you use (Crave's skills default to Mermaid), and which forms and traps
  should an author know about? `/spec:show-me` follows this list when it draws.

### Before an ADR is committed

- Which checks must an ADR pass before it is committed?

## Writing Tone for Design Documents

- How should ADRs, specs and other long-lived documents be written: audience, voice, what to leave
  out?

## Licensing

- What licence header, if any, goes at the top of each source file? Give it verbatim.
