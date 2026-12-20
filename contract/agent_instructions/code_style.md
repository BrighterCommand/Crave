# Code Style

> **Stub from Crave.** This file is part of the `.agent_instructions` contract: Crave's skills
> read it for this project's own rules. Crave created it because the project had none, and never
> overwrites it. Answer the questions under each heading, then delete them and this note. Keep the
> headings: skills cite them by name.

## Naming and Layout

- Which naming conventions apply (types, members, fields, locals, constants, files)?
- Where do you differ from the language's standard conventions?
- How are files organised: one type per file, folder per namespace?

## Language Features

- Which features are preferred or avoided (nullable reference types, primary constructors,
  expression-bodied members, records, `var`)?
- How is async code written and named? Do you support sync and async APIs side by side?

## Modularity

- How is code split into assemblies, packages or modules, and what decides where a new type goes?

## Comments

- Where may comments go? Point to `documentation.md` § *Comments in Code* rather than repeating it.

## Structural and Behavioural Changes

- Do you separate structural changes (renames, moves, extractions) from behavioural ones in
  separate commits? `/refactor:tidy-first` assumes you do.
