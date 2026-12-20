# Testing

> **Stub from Crave.** This file is part of the `.agent_instructions` contract: Crave's skills
> read it for this project's own rules. Crave created it because the project had none, and never
> overwrites it. Answer the questions under each heading, then delete them and this note. Keep the
> headings: skills cite them by name.

## TDD Style

Crave's `/tdd:test-first` runs red, approval, green, refactor, with the approval gate armed by
default, and `/spec:gear` shifts it. Record here only what this project adds:

- What kind of tests do you write (developer tests, unit tests, acceptance tests), and what does a
  failing test implicate?
- How are tests named and laid out (for example `When_X_Should_Y`, one behaviour per file,
  Arrange/Act/Assert)?
- Which test framework and assertion style do you use?

### The review gear

- Does this project change the default gear, or limit when a spec may shift to `review-after`?
  If not, say "Crave's default: `review-before`".

## Test Scope and Isolation

- What is the unit of a test: a class, a module, a behaviour through a public entry point?
- When may a test widen its surface, and when must it stay narrow?

## Test Doubles

- Do you use mocks, fakes or stubs, and when? Which library, if any?
- Where do shared doubles live, and how are they named?
- How does a test wait for background work?

## Integration Tests

- Which tests need real infrastructure (databases, brokers, containers), and how are they marked
  or separated?
- Which backends or providers must behave the same, so that a change to one needs the same change
  and test in the others?
- How are they run? Name the command in `build_and_development.md`.
