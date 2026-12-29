---
id: 0101-merge-train
title: "A Merge Train for Batches of Done Pull Requests, with Known Flakes as a Contract File"
status: Accepted
author:
  - "Ian Cooper"
created: 2026-12-29
summary: "/pr:merge-train plans, orders and merges a batch of done pull requests one at a time, behind an owner approval gate. A script, merge_train.cs, does the deciding from files: plan (eligibility and order from gh pr list JSON), conflicts (each PR into the base, each pair, and all together, with git merge-tree, touching no working tree) and flakes (a failure is a known flake only when its name and signature match an entry in .agent_instructions/known_flaky_tests.md and the PR changes none of the paths the entry covers; then rerun once, else stop). The command gathers facts with gh and git and makes every outward call. Known flakes are a new contract file whose table format is a Crave section; the ready label, merge method and combined build are an optional Merge train section of build_and_development.md. The train detects a merge queue and adds PRs to it instead of merging. Progress is kept in PROMPT.md so a new session can resume."
tags:
  - "meta"
  - "workflow"
  - "testing"
---

# 0101. A Merge Train for Batches of Done Pull Requests, with Known Flakes as a Contract File

Date: 2026-12-29

## Status

Accepted

## Context

More contributions are AI-assisted, so more pull requests reach "done" at the same time. Brighter's
`master` requires a branch to be up to date (`strict`), a passing `build` check and one approving
review. Each merge leaves the next PR behind, so a batch is merged by hand, one PR at a time:
update the branch, approve waiting fork runs, watch CI, sort out failures, merge, check `master`,
next. On 2026-12-24 six Brighter PRs (#4919–#4927) were merged this way, with a pairwise
`git merge`, then an octopus merge in a scratch worktree, then a build and the broker-free suites,
to catch two PRs that each pass alone but break together (Crave issue #29).

The step that needs judgement is deciding whether a failure is safe to merge past. A known flaky
test that fails with its usual message, in a PR that does not touch it, is noise. The same test
failing with a new message, or in a PR that changes the code under it, may be the PR's fault.
Made case by case, that call drifts: it is easy to wave a real failure through as "flaky again".

Brighter plans to turn on GitHub's merge queue, which takes over the update, CI and merge loop. The
plan and the flake decision are still needed with it.

## Decision

Add a `pr` command family with one command, `/pr:merge-train`, and a script,
`.agents/crave/scripts/pr/merge_train.cs`.

### 1. The script decides; the command acts

The script reads files and prints its findings. It calls no GitHub API and changes no branch, so
its rules are tested offline (`merge_train_tests.cs`, self-contained, run in the `crave` CI job).
The command gathers the facts with `gh` and `git`, runs the script, and makes every call that
leaves the machine.

- **`plan`** reads `gh pr list --json` output and excludes drafts, PRs that conflict with the
  base, PRs whose mergeability GitHub has not computed, unapproved PRs and PRs without the ready
  label, giving the reason for each. It orders the rest: PRs that fix a known flake first (they
  close an issue the flakes list names, or their title says so), then PRs that change the same
  files next to each other (a group sharing any file, transitively), else by number.
- **`conflicts`** merges each PR into the base, each pair, and all of them in the planned order,
  with `git merge-tree --write-tree`. It touches no working tree, index or branch; the merge
  commits it makes are unreferenced objects. With `--keep` it checks the combined result out into a
  new worktree for the combined build. It needs git 2.38 or later.
- **`flakes`** takes a failed job's failing tests (name and message, which the command extracts
  from the log, because each test runner prints them differently) and the PR's changed files. A
  failure is a known flake only when all three hold: its name matches an entry's test (exactly, or
  with `*`), its message contains the entry's signature, and the PR changes none of the entry's
  covered paths. Exit 0 means rerun the failed jobs; anything else stops the train. A failed job
  that names no test is never a flake.

### 2. The owner approves the plan

The plan is read-only. The command presents the mode (direct or queue, strict or not), the order,
the excluded PRs, the conflicts and combined-build results, and every outward step it will take:
updating branches, approving named waiting runs, rerunning known flakes, merging with the
project's merge method. Nothing outward happens before the owner approves (✋). A PR whose head
changes after the approval needs approving again.

The command never merges an unapproved PR or one outside the plan, never uses `--admin` unless the
owner says so for that PR in the session, and never changes labels, settings or the flakes list
without asking. It reruns a known flake once; a second failure stops the train.

### 3. Known flakes are a contract file

`.agent_instructions/known_flaky_tests.md` is a new contract file, so every project keeps known
flakes in the same form and the script reads them the same way. Its § *Known flaky tests* holds a
table with the columns Test, Signature, Covers and Issue. The rules and the table's header are
Crave sections (`about`, `flaky-format`), because the script depends on them; the rows are the
project's. The heading is in `required_headings.txt`.

### 4. The ready label, merge method and combined build are project facts

They go in an optional § *Merge train* in `build_and_development.md`. A project without it is
asked for the label and merge method, and the combined build is skipped. The section is not a
required heading, because a project that never runs a train needs none of it.

### 5. A merge queue changes only the run step

The command asks GraphQL for the base branch's `mergeQueue`, which reports a queue whether it was
turned on in classic branch protection or in a ruleset; the REST rules API reports only the
latter, and Brighter's queue is the former. When a queue is present, it adds each
approved PR to the queue in order (`gh pr merge --auto`) and watches, instead of updating and
merging itself. Failures are sorted the same way; rerunning a known flake means queueing again,
once.

### 6. State for the next session

The command keeps a progress table in `PROMPT.md`, the local work-state file the spec skills also
use, after every step that changes a PR's state. `/pr:merge-train resume` carries on from it.

## Consequences

### Positive

- The flake decision follows written rules, and a project's list of flakes is reviewable in one
  place, with an issue per entry.
- PRs that break only in combination are found before the first merge, not after the third.
- The script's rules are tested without GitHub, on Linux and Windows.

### Negative

- `crave install` creates a `known_flaky_tests.md` stub in every project, including those that
  never run a train.
- The command extracts failing tests from logs by reading them; a runner whose output it misreads
  produces a wrong failures file. The script then sees an unknown failure and stops, which is the
  safe direction.
- Existing projects keep their `build_and_development.md`, so they lack § *Merge train* until an
  adoption walk adds it.

### Risks and Mitigations

- **A signature too broad turns real failures into flakes.** The stub asks for text specific to the
  flake, and Covers stops a PR that touches the test or the code under it.
- **A merge can't be taken back.** The gate, the one-rerun limit and the base-branch CI check after
  each merge bound the damage; a red base stops the train.

## Alternatives Considered

- **Flakes as GitHub issues with a `flaky` label.** No new file, but the signature and covered paths
  would live in free-form issue bodies, read differently per project. The contract file names the
  issue instead.
- **The full test command for the combined build.** Simple, but in Brighter most suites need
  brokers or databases; a per-project command lets each name what runs with no infrastructure.
- **Only a conflict check, no combined build.** It misses two PRs that merge cleanly but break the
  build or tests together, which is the case that prompted the check.
- **A `ci:` namespace.** The command works on pull requests; `pr:` leaves room for other PR tools.
- **Let the agent judge flakes.** Faster to write, but the decision would drift and could not be
  tested.

## References

- Crave issue #29
- `.claude/commands/pr/merge-train.md`, `.agents/crave/scripts/pr/merge_train.cs`
- `contract/agent_instructions/known_flaky_tests.md`
