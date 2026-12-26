---
id: 0099-one-implementation-driver
title: "One Implementation Driver: the Gear Decides the Gate, the Batch Decides How Far"
status: Accepted
author:
  - "Ian Cooper"
created: 2026-12-26
summary: "/spec:implement becomes the only driver of tasks.md. The review gear, resolved per task, decides whether the approval gate fires; a new --batch option (N tasks, a phase, or all) decides how far one run goes, and the next run starts at the first unchecked task. A task in review-after runs unattended: a fresh sonnet sub-agent does the cycle while the main agent selects, commits and marks, a failed or unrecognised task is marked [!] and the run goes on, and RALPH_STOP, the batch's end or K failures stop it. A task in review-before runs inline and gated, so a downshift mid-batch makes the next task wait at the approval question. The gear is set only with /spec:gear: /spec:implement loses its --review-before and --review-after flags. /spec:ralph-implement becomes a pointer to /spec:gear review-after, then /spec:implement --batch all. Amends ADR 0071, which kept two drivers and gave /spec:implement the gear flags."
tags:
  - "meta"
  - "workflow"
  - "testing"
---

# 0099. One Implementation Driver: the Gear Decides the Gate, the Batch Decides How Far

Date: 2026-12-26

## Status

Accepted

Amends [0071](0071-tdd-review-gear.md): its consequence that implementation has two drivers,
`/spec:implement` and `/spec:ralph-implement`, no longer holds, and nor does its
`/spec:implement --review-before|--review-after` sugar for `/spec:gear`. Touches
[0089](0089-slips-resolver-and-routing.md)'s `unattended_driver` (see *Consequences*).

## Context

ADR 0071 separated two things `/spec:ralph-implement` had conflated: the task-list format and
whether the approval gate fires. One `tasks.md` remained, and the gate became the **review gear**.
It kept two commands as two *drivers*: `/spec:implement`, one task at a time in whichever gear is
set, and `/spec:ralph-implement`, a self-driving loop that is always `review-after`.

Once the gear exists, the drivers differ in how far a run goes and how the work is executed, not
in what the user decides:

| | `/spec:implement` | `/spec:ralph-implement` |
|---|---|---|
| Gate | the gear | always `review-after` |
| How far | one task; in `review-after`, on to the end of the gear's scope | a bound: N tasks, N turns or a token budget |
| Execution | inline, in the main agent | a fresh `sonnet` sub-agent per task; the main agent selects, commits and marks |
| A failed or unrecognised task | stops and asks | marked `[!]`, the loop goes on |
| Stopping | the user | `RALPH_STOP`, a gear downshift, the bound, the scope, all done |
| Long runs | context grows | `ScheduleWakeup` re-enters across context windows |

So `/spec:implement --review-after` is already an unattended driver, but a worse one than ralph:
it grows one context, stops on the first failure, and has no kill-switch. The owner's question in
Brighter's smoke test of Crave was why both are needed: set the gear, choose a batch (N tasks, a
phase, or to the end), and let the next run pick up after it.

## Decision

`/spec:implement` is the one driver of `tasks.md`.

### 1. The batch

`/spec:implement [task-number] [--batch N | --batch phase | --batch all]`

- `task-number` keeps its meaning: start at that task. Without it, start at the first unchecked
  task, as now.
- `--batch N` runs N tasks; `--batch phase` runs to the end of the section of `tasks.md` the first
  task is in (a heading's section, as the gear's `scope:` reads one); `--batch all` runs until no
  unchecked task remains. The default is **one task**, so `/spec:implement` alone behaves as now.
- A task counts towards the batch when it completes (`GREEN`, `CHARACTERISED`,
  `ALREADY_COMPLETE`). The checkboxes in `tasks.md` are the only progress record, so the next run
  starts at the first unchecked task.

The batch is how far *this run* goes. The gear's `scope:` is where the gate is *off*. They are
independent: a batch may cross out of the gear's scope, and the tasks after it are then gated.

### 2. The gear is set only with `/spec:gear`

ADR 0071 gave `/spec:implement` `--review-before` and `--review-after` flags as sugar for
`/spec:gear`. They go. With one driver they were a second way to set the gear, and the only reason
`/spec:implement` asked a setup question (the gear's reason). Setting the gear and running tasks are
separate decisions, and `/spec:gear` is where the scope and the reason belong. `/spec:implement`
reads the gear and never writes it; given one of the old flags, it stops and names the
`/spec:gear` command.

### 3. The gear, per task

The gear is resolved before every task with 0071's algorithm, as now. It decides how that task
runs:

- **`review-before`:** inline in the main agent, Red → approval → Green → Refactor, as today.
  Within a batch, the run does not ask "continue to the next task?": the batch already answered.
- **`review-after`:** unattended. A fresh `sonnet` sub-agent runs the cycle and returns ralph's
  structured result; the main agent owns task selection, the leftover-mutation check, the two
  commits and the checkbox. The task-shape dispatch table moves from `ralph-implement.md` into
  `implement.md`. No question is asked mid-run: a failed or unrecognised task is marked `[!]` with
  the reason, and the run goes on.

### 4. Stopping

Before every task the run stops when any of these holds: `RALPH_STOP` exists at the repository
root; the batch is complete; no unchecked task remains; or **K tasks have failed this run**
(default 3).

A downshift is not a stop. When the gear is shifted to `review-before` mid-batch, from another
terminal, or the batch runs past the end of the gear's `scope:`, the next task is simply gated:
it runs inline and waits at the approval question. Waiting loses nothing, and a downshift means
someone wants to review. The failure cap replaces
ralph's *turns* and *budget* bounds, whose purpose was to end a run of failures.

`ScheduleWakeup` carries a long unattended batch across context windows, with the batch and the
counters in the wake-up prompt, as ralph does now.

### 5. Model advice

The advice follows the gear of the first task: `sonnet` for a gated run; `opus` with auto mode
for an unattended one, with `sonnet` sub-agents. It is advice, as now, never a block.

### 6. `/spec:ralph-implement`

It becomes a pointer, as `/bugfix:fix` did: it tells the user the two commands,
`/spec:gear review-after` (unless the gear is already there) and then
`/spec:implement --batch all` (or `--batch N` for its old `count`), and does nothing else. Files Crave stops shipping stay in projects, so a pointer is better than a stale copy.

## Consequences

### Positive

- One command to learn: the gear and the batch are the two decisions, and both are visible.
- An unattended run of `/spec:implement` gets ralph's safety: fresh context per task, the
  leftover-mutation check, `[!]` and go on, the kill-switch.
- A batch can mix gears, so "run this phase, gated where the gear says" is one command.

### Negative

- `implement.md` grows by the dispatch table, the sub-agent prompt and the result format, which
  move from `ralph-implement.md`.
- Two execution paths still exist inside one command, chosen per task by the gear.

### Routing

[0089](0089-slips-resolver-and-routing.md)'s route report names `/spec:ralph-implement` as
`next.unattended_driver`, and the next-step line prints `Unattended: …`. In the first step the
resolver is unchanged and the name resolves to the pointer. A later step sets
`unattended_driver` to `null` (the field stays, so old readers parse), regenerates the routing
fixtures, and drops the `Unattended:` clause from the next-step template in every copy.

### Risks and Mitigations

- **Risk: an unattended run asks a question and stalls.** Mitigation: as in ralph, questions are
  allowed only before the first task; `review-after` tasks mark `[!]` instead of asking.
- **Risk: an unattended batch reaches a gated task with nobody watching.** It waits at the
  approval question, which loses no work. To end the run instead, bound the batch to the gear's
  scope (`--batch phase`) or use `RALPH_STOP`.

## Alternatives Considered

- **Keep both drivers** (0071's decision). The gear already carries the distinction ralph was
  created for; two commands keep two descriptions of the same rules in step, and
  `/spec:implement --review-after` stays the weaker unattended driver.
- **Make `/spec:implement` always delegate to a sub-agent.** A gated task would then need a
  sub-agent for RED, the gate in the main agent, and another for GREEN, handing context across
  for no gain while the user is watching.
- **A bare number for the batch.** It would collide with `task-number`.

## References

- [0071 — the TDD review gear](0071-tdd-review-gear.md)
- [0089 — slips, resolver and routing](0089-slips-resolver-and-routing.md)
- `.claude/commands/spec/implement.md`, `.claude/commands/spec/ralph-implement.md`,
  `.claude/commands/spec/gear.md`
