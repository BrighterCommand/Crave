# Testing

> **Stub from Crave.** This file is part of the `.agent_instructions` contract: Crave's skills
> read it for this project's own rules. Crave created it because the project had none. Text between
> `crave:begin` and `crave:end` markers is Crave's: Crave updates it on install, and the project
> check fails if it is edited. Everything else is the project's, and Crave never touches it. Answer
> the questions under each heading, then delete them and this note. Keep the headings: skills cite
> them by name.

## TDD Style

<!-- crave:begin tdd-gate -->
**Always use `/tdd:test-first <behaviour>` to write a new test.** Do not write a test file by hand
and go on to the implementation.

- Red: write a failing test. **Stop and ask for approval.** The user reviews the test in their
  IDE, not in the CLI output. Do not run it further or start the implementation until they approve.
- Green: write the least code that makes the test pass.
- Refactor: improve the design, with the tests green.

The approval gate is **armed by default**. Only a deliberate, recorded and scoped gear shift that
the user makes with `/spec:gear` disarms it. Never disarm it by assumption, because a note in a
scratch file says so, or because the tasks look repetitive.
<!-- crave:end tdd-gate -->

*What this project adds:*

- What kind of tests do you write (developer tests, unit tests, acceptance tests), and what does a
  failing test implicate?
- How are tests named and laid out (for example `When_X_Should_Y`, one behaviour per file,
  Arrange/Act/Assert)?
- Which test framework and assertion style do you use?

### The review gear

<!-- crave:begin review-gear -->
Whether the approval gate fires is a **gear**: `review-before` (armed, the default) or
`review-after` (RED is still proved first; the tests are reviewed as a batch afterwards).

- The gear belongs to one spec, is recorded in `specs/{spec}/.current-gear` and is shifted only
  with `/spec:gear`. `/spec:implement` honours it; `/spec:ralph-implement` is always `review-after`.
- A standalone `/tdd:test-first` or `/bugfix:test` is always gated.
- A missing or unreadable gear, or a task outside the gear's scope, means `review-before`. If in
  doubt, the gate is armed.
<!-- crave:end review-gear -->

*What this project adds:* does it limit when a spec may shift to `review-after`? If not, delete
this line.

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
