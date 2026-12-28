---
id: 0100-generated-suites-drive-a-new-backend
title: "A Generated Suite Drives the Implementation of a New Backend"
status: Accepted
author:
  - "Ian Cooper"
created: 2026-12-28
summary: "A new task shape, GENERATE + IMPLEMENT, makes a generator's rendered suite the test-first specification for a new backend: render the suite, observe it fail, approve it in the review-before gear, then implement until it passes, committing the rendered files and the implementation together. RED is a build that fails only on the types and members the task adds, or generated tests that fail; any other build error, or a suite that passes before implementation, goes to a person. GENERATE keeps its meaning: re-render to confirm behaviour that exists. /spec:tasks, /spec:review, /spec:show-me and /spec:implement know both. Extends ADR 0071's GENERATE amendment."
tags:
  - "meta"
  - "workflow"
  - "testing"
---

# 0100. A Generated Suite Drives the Implementation of a New Backend

Date: 2026-12-28

## Status

Accepted

Extends [0071](0071-tdd-review-gear.md)'s amendment that defined the `GENERATE` task shape.

## Context

Some projects render test suites with a generator: Brighter renders the same outbox, inbox and
trip-store suites for every backend from one template. ADR 0071's amendment gave
`/spec:implement` a `GENERATE` shape: render the files, build, run them, and expect them to pass.
A failing generated suite fails the task.

That fits re-rendering a suite for behaviour that exists. It does not fit the owner's preferred
process for a **new backend**: render the standard suite first, watch it fail, and implement the
backend until it passes. There, the generated suite *is* the test, written by the generator
instead of by hand. Under `GENERATE` alone, a task list for a new backend had to implement it
against hand-written tests and render the suite afterwards, duplicating what the generated suite
already specifies. Brighter's #4895 (an Oracle trip store) met this: its generator task had to
come before the store existed, and could not.

## Decision

A new task shape, **`GENERATE + IMPLEMENT`**:

1. Run the generator exactly as the task says. The rendered files are never written or edited by
   hand.
2. **RED** is the rendered suite failing before any implementation, in one of two ways: the build
   fails **only** on the types and members the task will add, which the task's `RED:` bullet names;
   or it builds and generated tests fail. Any other build error, or a suite that passes before any
   implementation, stops the task: a gated run asks, an unattended run marks it `- [!]`.
3. In the `review-before` gear, the approval gate is on the **rendered suite**, before any
   implementation, as for a hand-written test.
4. **GREEN** is the minimum implementation that makes the rendered tests, any audit the task names,
   and the full suite pass.
5. One change commit (`feat:`) holds the rendered files and the implementation; the checkbox tick
   is its own commit, as for every task.

`GENERATE` keeps its meaning: re-render a suite to confirm existing behaviour, expected to pass.

In a task list, a backend's `GENERATE + IMPLEMENT` task comes **before** its hand-written tasks,
which cover what the generated suite does not; a `GENERATE` task comes **after** the tasks that
add what its tests use. `/spec:tasks` carries a template for each, `/spec:review tasks` flags a new
backend whose generated suite only confirms afterwards, and `/spec:show-me` counts each tag.

## Consequences

### Positive

- A new backend is built test-first against the standard suite, with no hand-written duplicate of
  it.
- The rendered suite is reviewed before implementation, as a hand-written test would be.

### Negative

- A build failure can be RED, which says less than a failing assertion. The rule that it must fail
  only on the types and members the task adds, named in the task, keeps it honest.
- One change commit is larger than a hand-written TEST + IMPLEMENT cycle, since a generated suite
  covers many behaviours.

## Alternatives Considered

- **Only `GENERATE`, ordered after the implementation** (the first draft of the fix for #4895).
  The generated suite then only confirms, and the backend is built against hand-written tests that
  repeat it.
- **Hand-written stubs first, so the rendered suite always builds.** Stubs written to make tests
  compile are implementation the tests did not ask for.

## References

- [0071 — the TDD review gear](0071-tdd-review-gear.md), its `GENERATE` amendment
- `.claude/commands/spec/tasks.md`, `.claude/commands/spec/implement.md`,
  `.claude/commands/spec/review.md`, `.claude/commands/spec/show-me.md`
