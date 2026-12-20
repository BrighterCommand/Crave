# Design Principles

> **Stub from Crave.** This file is part of the `.agent_instructions` contract: Crave's skills
> read it for this project's own rules. Crave created it because the project had none, and never
> overwrites it. Answer the questions under each heading, then delete them and this note. Keep the
> headings: skills cite them by name.

`/spec:design`, `/adr`, `/spec:review` and `/refactor:smells` read this file to judge a design.

## Approach

- Which design method do you follow (for example Responsibility-Driven Design), and what does it
  ask of a new type: a role, responsibilities, collaborators?

## Interfaces and Extension Points

- When do you introduce an interface? How are interfaces named?
- How do users extend or replace your behaviour?

## Visibility

- What decides whether a type is public or internal? Do tests reach internals, and how?

## Domain Types

- When must a primitive be replaced by a domain type?

## Principles

- Which rules of thumb settle a design argument (simplicity, no duplicated knowledge, small
  methods, one level of indentation)?
- What should `/refactor:smells` treat as acceptable in this code base, and what should it flag
  more strictly than Fowler does?
