# Documentation

> **Stub from Crave.** This file is part of the `.agent_instructions` contract: Crave's skills
> read it for this project's own rules. Crave created it because the project had none, and never
> overwrites it. Answer the questions under each heading, then delete them and this note. Keep the
> headings: skills cite them by name.

## API Documentation

- Which members need documentation comments, and in what format?

## Comments in Code

`/refactor:tidy-comments`, `/spec:review` and `/bugfix:fix` check code against this section.

- Where may a comment go: on public members, on private members, inside method bodies?
- Which comments are never allowed (issue or PR references, change history, notes to a reviewer)?
- What should replace a comment that explains a block of code (for example Extract Method)?
- Which markers are allowed in tests (for example `//Arrange` `//Act` `//Assert`)?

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
