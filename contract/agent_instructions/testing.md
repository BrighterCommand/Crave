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

<!-- crave:begin tdd-style -->
- Use TDD where possible.
- Name test methods in the format: When_[condition]_should_[expected_behavior].
- Name test classes `[Behavior]Tests`: the `When_` convention is for method names and file names
  only, never class names. For example `OrderTotalCalculationTests`.
- Prefer a test case per file.
- Name test files for the test method in the file, i.e. When_[condition]_should_[expected_behavior].cs
- If you have multiple test cases per file (e.g. shared complex set up), the class name should
  describe the behavior being tested across all tests, and the file is named after the happy path
  test method.
- Ensure all new features and bug fixes include appropriate test coverage.
- We write developer tests
  - Failure of a test case implicates the most recent edit.
  - Do not use mocks to isolate the System Under Test (SUT).
    - We prefer developer tests that implicate the most recent edit, not isolation of classes.
- Where possible, avoid writing tests after.
  - This will not give you scope control - only writing the code required by tests.
    - You should only write the code necessary for a test to pass; do not write speculative code.
  - It will not push you to focus on design of your classes for behavior.
    - Pay attention to the usability of your class and method; it should be self-describing.
  - We accept test after when working with I/O implementations, where test-first is impractical.
- Tests should confirm the behavior of the SUT.
  - A test is a specification-first exploration of the behavior of the system.
    - A test provides an executable specification, of a given behavior.
  - Tests should be coupled to the behavior of the system and not to the implementation details.
    - It should be possible to refactor implementation details, without breaking tests.
  - Tests should use the Arrange/Act/Assert structure; make it explicit with comments i.e. //Arrange //Act //Assert
    - The Arrange should set up any pre-conditions for the test.
    - The Arrange code should be within the constructor of the test class, if shared by multiple tests
    - The Arrange code should use the Evident Data pattern.
      - In Evident Data we highlight the state that impacts the test outcome.
      - We may use the Test Data Builder pattern to hide noise, so as to focus on Evident Data.
- The trigger for a new test is a new behavior.
  - The trigger for a new test is NOT a new method.
  - The next test should always be the most obvious step you can make towards implementing the requirement
<!-- crave:end tdd-style -->

*What this project adds:*

- Which test framework and assertion library do you use?
- Any naming or layout rules beyond those above, with examples from this code base.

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

*What this project adds:* does it limit when a spec may shift to `review-after`, or name conventions
that hold in both gears? If not, delete this line.

## Test Scope and Isolation

<!-- crave:begin test-scope -->
- Only test exports from an assembly
  - To be clear, this means an access modifier of public on methods on public classes.
  - Do not test details, such as methods on internal classes, or private methods.
- Do not expose more than is necessary from an assembly
  - An assembly is a module, it's surface area should be as narrow as possible.
  - Do not make export classes or methods from a module to test them; we only test exports from modules, not implementation details.
  - By following the rules for only testing behaviors, you only need to write tests for the behaviors exposed from the module not its details.
  - Private or Internal classes used in the implementation do not need tests - they are covered by the behavior that led to their creation.
<!-- crave:end test-scope -->

### Narrow and deep — and when widening the surface is legitimate

<!-- crave:begin narrow-and-deep -->
- The goal these rules serve is a module that is **narrow and deep**, not wide and shallow: a small
  surface hiding substantial behaviour. The rules above, and *No InternalsVisibleTo* below, all
  forbid the same one thing — **coupling a test to the module's implementation details**.
- Read that way, "do not export to test" is **conditional, not absolute**. What it forbids is
  widening the surface to reach *inside*. Before widening, ask:
  **is there a path through the module's existing exports to the behaviour under test?**
  - If there is, widening is unjustified — test through that path.
  - If there is not, exporting may be the only way to test the behaviour at all. Then widen
    **honestly**: make it public, and record what was widened and why (in the ADR, or the PR).
- **Having to widen is a design signal, not just a cost.** If no existing export reaches the
  behaviour, the module's contract may be missing a name for something it already depends on
  internally. Ask what the new export *says about the module* before assuming it is a testing
  concession:
  - A widening that other callers would genuinely want is a real term of the contract, and the fact
    that a test wanted it first is incidental.
  - A widening that only a test could ever want is a smell. The design is probably wrong somewhere
    else, and the export is hiding that rather than fixing it.
- The honest check, after the fact: does anything other than a test ever call it? If nothing ever
  does, it was a testing concession after all, and should be revisited.
<!-- crave:end narrow-and-deep -->

## Tests Exercise the Production Path

<!-- crave:begin production-path -->
- **A test that drives a path production never takes has no value.** It does not protect behaviour; it pins an implementation, and it keeps that implementation alive by making its removal look like a regression.
- Where a public seam can be reached in more than one way, a test must reach it the way production does — supplying the collaborators production supplies, obtained the way production obtains them. A hand-rolled stand-in for something the framework always provides tests a configuration no user has.
- **When a design change removes a path that only tests were exercising, rewrite the tests onto the production path. Do not keep the path so that the tests keep passing.** Preserving a code path for its tests inverts the relationship: the tests exist to protect behaviour users depend on, not to protect themselves.
- This is not a licence to weaken coverage. Rewriting a test onto the production path should assert the same property; if the property can no longer be asserted there, that is a finding about the design, not a reason to keep the old path.
<!-- crave:end production-path -->

## No InternalsVisibleTo

<!-- crave:begin no-internals-visible-to -->
- **NEVER use `InternalsVisibleTo` to expose internal classes for testing.**
- Internal classes should NOT be driven by unit tests directly.
- Internal classes should emerge as implementation details through refactoring:
  1. First, implement behavior in the public class (keep it simple)
  2. As complexity grows, extract internal helper classes through refactoring
  3. Tests always go through the public interface - internal classes are covered by those tests
- If you need to inject a dependency for testing (e.g., randomness, I/O), make the interface **public** so it can be injected through the public API.
- **`InternalsVisibleTo` is rejected because it makes `internal` a lie.** The comfort of `internal`
  is that a member may be refactored freely, since every dependency on it lives inside the module.
  Once tests in another assembly bind to it, that is false — refactoring breaks them. The member has
  been made public in effect, just to a narrower audience, while the keyword still claims otherwise.
  Prefer honesty: make it public and record the widening (see *Narrow and deep* above), which at
  least forces the question of why it belongs on the module.
- The goal is that tests are coupled to behavior, not implementation. Refactoring internals should never break tests.
<!-- crave:end no-internals-visible-to -->

## Exploratory Tests for Implementation Details

<!-- crave:begin exploratory-tests -->
- You may write tests against a public class to explore and validate an algorithm or implementation detail during development.
- Once you are confident the detail is correct, make the class `internal` and delete the exploratory tests.
- The internal class must then be exercised indirectly through tests on the public classes that use it.
- Do not leave exploratory tests in the codebase — they couple tests to implementation details and prevent refactoring.
<!-- crave:end exploratory-tests -->

## Test Doubles

<!-- crave:begin test-doubles -->
- Do NOT use fakes or mocks for isolating a class.
  - We use developer tests: isolation is to the most recent edit, not a class.
  - Do not inject dependencies into a constructor or property for test isolation.
- You MAY use test doubles for I/O or the strategy pattern. Prefer real instances, then in-memory
  alternatives, then fakes, then mocks.
  - You may use a test double to replace I/O as it is slow and has shared fixture making tests
    brittle.
  - Consider writing in-memory replacements for I/O that could be used in a production system, over
    a fake or mock. Look for existing classes that use the naming convention `InMemory*`, and use
    that convention for your own.
  - If you are testing the implementation of an I/O adapter or an integration (a transport, a
    store, a DI container), create a suite of tests that use it directly to prove it works. Keep
    these in test assemblies of their own, so that the core tests, which substitute I/O, run
    without additional dependencies, and so that each suite shows what it needs to run.
- Only add code needed to satisfy a behavioral requirement expressed in a test.
  - Do not add speculative code, the need for which is not indicated by test.
<!-- crave:end test-doubles -->

*What this project adds:* which in-memory implementations and doubles already exist, where shared
doubles live, and how they are named.

### Waiting for background work

<!-- crave:begin waiting-for-background-work -->
Replace fixed `Thread.Sleep` or `Task.Delay` calls used to wait for background work with a signal
from the operation the test cares about. A fixed delay slows down fast runs and can expire too
early on a busy machine.

To make a one-shot signal, wrap the existing in-memory dependency and give the wrapper a
`TaskCompletionSource` created with `TaskCreationOptions.RunContinuationsAsynchronously`. Delegate
the operation to the wrapped dependency, then call `TrySetResult()` after it completes. Expose a
bounded wait, for example `_released.Task.WaitAsync(TimeSpan.FromSeconds(5))`. An early signal stays
observable, and a missing signal fails the test at the timeout.
<!-- crave:end waiting-for-background-work -->

*What this project adds:* examples of signals this code base already has, with a link to a test
that uses each.

## Integration Tests

- Which tests need real infrastructure (databases, brokers, containers), and how are they marked
  or separated?
- Which backends or providers must behave the same, so that a change to one needs the same change
  and test in the others?
- How are they run? Name the command in `build_and_development.md`.
