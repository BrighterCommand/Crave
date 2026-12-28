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

This holds for integration tests too. Where the behaviour already exists, take the
characterisation route `/tdd:test-first` describes (RED observed through a named mutation). There
is no test-after.

The approval gate is **armed by default**. Only a deliberate, recorded and scoped gear shift that
the user makes with `/spec:gear` disarms it. Never disarm it by assumption, because a note in a
scratch file says so, or because the tasks look repetitive.
<!-- crave:end tdd-gate -->

<!-- crave:begin tdd-style -->
- A test is an executable specification of one behaviour. The trigger for a new test is a new
  behaviour, not a new method; the next test is the most obvious step towards the requirement.
- Couple tests to behaviour, not to implementation: it must be possible to refactor without
  breaking a test. The sections below follow from this.
- Write only the code a test needs, and no speculative code. Writing the test first is what gives
  you that scope control, and it pushes the design towards usable, self-describing types.
- Name test methods `When_[condition]_should_[expected_behavior]`, and the file after the method:
  `When_[condition]_should_[expected_behavior].cs`.
- Name test classes `[Behavior]Tests`, for example `OrderTotalCalculationTests`. `When_` is for
  methods and files only, never classes.
- Prefer one test case per file. Where tests share complex set-up, put them in one file named after
  the happy-path test, in a class named for the shared behaviour.
- Use Arrange/Act/Assert, marked with `//Arrange`, `//Act` and `//Assert` comments. Shared Arrange
  code goes in the test class's constructor or the framework's per-test setup hook.
- Assume tests run in parallel, including tests in the same class: some frameworks do this by
  default. Never share mutable state between tests. A test that touches process-wide state (a
  static, an environment variable, a global logger or clock) uses the framework's opt-out from
  parallel runs.
- Use Evident Data: make the state that decides the outcome stand out, and hide the rest behind a
  Test Data Builder if it is noisy.
<!-- crave:end tdd-style -->

*What this project adds:*

- Which test framework and assertion library do you use?
- Does your test framework run tests in parallel by default, and how does a test opt out?
- Any naming or layout rules beyond those above, with examples from this code base.

### The review gear

<!-- crave:begin review-gear -->
Whether the approval gate fires is a **gear**: `review-before` (armed, the default) or
`review-after` (RED is still proved first; the tests are reviewed as a batch afterwards).

- The gear belongs to one spec, is recorded in `specs/{spec}/.current-gear` and is shifted only
  with `/spec:gear`. `/spec:implement` honours it, task by task.
- A standalone `/tdd:test-first` or `/bugfix:test` is always gated.
- A missing or unreadable gear, or a task outside the gear's scope, means `review-before`. If in
  doubt, the gate is armed.
<!-- crave:end review-gear -->

*What this project adds:* does it limit when a spec may shift to `review-after`, or name conventions
that hold in both gears? If not, delete this line.

## Test Scope and Isolation

<!-- crave:begin test-scope -->
- A module is an assembly. Test it through its exports: public members of public types. Do not test
  private members or internal types directly; the behaviour that led to them covers them.
- Keep a module's surface narrow: do not export something only to test it. *Narrow and deep*
  below says when widening is legitimate.
- A failing developer test implicates the most recent edit. Isolation is between modules, not
  between classes: inside the module under test, use the real classes (see *Test Doubles*).
<!-- crave:end test-scope -->

### Narrow and deep — and when widening the surface is legitimate

<!-- crave:begin narrow-and-deep -->
- The goal is a module that is **narrow and deep**: a small surface hiding substantial behaviour.
  The rules here and in *No InternalsVisibleTo* forbid one thing: **coupling a test to the module's
  implementation details**.
- So "do not export to test" is conditional. Before widening, ask whether a path through the
  module's existing exports reaches the behaviour. If one does, test through it. If none does,
  widen **honestly**: make it public, and record what was widened and why, in the ADR or the PR.
- **Having to widen is a design signal.** The module's contract may be missing a name for something
  it already depends on. A widening other callers would want is a real term of the contract. One
  that only a test could want is a smell: the design is wrong somewhere else, and the export hides
  it. Check after the fact: if nothing but a test ever calls it, revisit it.
<!-- crave:end narrow-and-deep -->

## Tests Exercise the Production Path

<!-- crave:begin production-path -->
- **A test that drives a path production never takes has no value.** It pins an implementation
  instead of protecting behaviour, and makes removing that implementation look like a regression.
- Where a public seam can be reached in more than one way, reach it the way production does, with
  the collaborators production supplies, obtained the way production obtains them. A hand-rolled
  stand-in for something the framework always provides tests a configuration no user has.
- **When a design change removes a path only tests were exercising, move the tests onto the
  production path; do not keep the path so that the tests keep passing.** The moved tests must
  assert the same property. If it can no longer be asserted there, that is a finding about the
  design, not a reason to keep the old path.
<!-- crave:end production-path -->

## No InternalsVisibleTo

<!-- crave:begin no-internals-visible-to -->
- **Never use `InternalsVisibleTo` to reach internal types from tests.** It makes `internal` a lie:
  `internal` promises a member can be refactored freely because every dependency on it is inside
  the module, and a test in another assembly breaks that promise. If a type must be reached from
  outside, make it public and record the widening (see *Narrow and deep*).
- Internal types emerge through refactoring: implement the behaviour in the public type first, then
  extract internal helpers as complexity grows. The tests through the public type cover them.
<!-- crave:end no-internals-visible-to -->

## Exploratory Tests for Implementation Details

<!-- crave:begin exploratory-tests -->
- The one sanctioned exception to testing only exports, and a temporary one: while developing an
  algorithm, you may make its class public and test it directly to explore it.
- Once you are confident, make the class `internal` and delete the exploratory tests. The tests
  on the public types that use it now cover it. Never leave exploratory tests behind.
<!-- crave:end exploratory-tests -->

## Test Doubles

<!-- crave:begin test-doubles -->
- **A unit is a module.** A test may replace a type with a test double only when that type belongs
  to **another** module: it is a port of that module. Never use a double for a type in the module
  under test; inside the module, use the real classes.
- An integration test then replaces the double with the other module itself, and proves the two
  work together.
- I/O usually has its concrete implementation in another module (a transport, a store), so I/O is
  the usual thing to double. Doubling it also keeps the module's tests fast and free of shared
  fixtures.
- A double is injected through the module's public API, so the type it replaces is public. Never
  add an injection point only to isolate classes within one module.
- Prefer, in order: an in-memory implementation good enough for production use (name it
  `InMemory*`, and look for an existing one first), then a fake, then a mock.
- Test an adapter or integration (a transport, a store, a DI container) with a suite that uses the
  real dependency, in a test assembly of its own. The module's other tests then run without that
  dependency, and each suite shows what it needs to run.
<!-- crave:end test-doubles -->

*What this project adds:* which in-memory implementations and doubles already exist, where shared
doubles live, and how they are named.

### Waiting for background work

<!-- crave:begin waiting-for-background-work -->
Do not wait for background work with a fixed `Thread.Sleep` or `Task.Delay`: it slows fast runs and
can expire too early on a busy machine. Wait for a signal from the operation the test cares about.

To make a one-shot signal, wrap the in-memory dependency the operation uses. Give the wrapper a
`TaskCompletionSource` created with `TaskCreationOptions.RunContinuationsAsynchronously`; delegate
to the wrapped dependency, then call `TrySetResult()`. Expose a bounded wait, such as
`_released.Task.WaitAsync(TimeSpan.FromSeconds(5))`, so an early signal stays observable and a
missing one fails the test at the timeout.
<!-- crave:end waiting-for-background-work -->

*What this project adds:* examples of signals this code base already has, with a link to a test
that uses each.

## Integration Tests

- Which tests need real infrastructure (databases, brokers, containers), and how are they marked
  or separated?
- Which backends or providers must behave the same, so that a change to one needs the same change
  and test in the others?
- How are they run? Name the command in `build_and_development.md`.
