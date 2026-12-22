---
id: 0098-approval-commits-the-approved-files
title: "Approval Commits the Approved Files"
status: Accepted
author:
  - "Ian Cooper"
created: 2026-12-22
summary: "Before an approver writes a step's marker, step 7 of the sub-flow instructions checks with git status that every approved file is committed. If any is not, it shows the working tree and asks the user to commit the approved files, commit them with the other changes listed, or cancel; it commits by name and writes no marker on cancel. The provenance line's sha then names a commit that holds what was approved. Hand-written files are approved the same way. This amends ADR 0090, which accepted that the sha did not prove the artefact was committed."
tags:
  - "meta"
  - "workflow"
---

# 0098. Approval Commits the Approved Files

Date: 2026-12-22

## Status

Accepted

Amends [0090](0090-approval-sub-flows.md): its consequence "The provenance line adds the commit sha
the approver was on, which does not prove the artefact was committed" no longer holds.

## Context

An approver (`/spec:approve`, or a flow's own marker-writer such as `/refactor:modules-approve`)
runs the step's approval sub-flow and then appends a provenance line,
`approved: step={step} artefacts={approved} sha={sha}`, to the step's marker. The sha is `HEAD`.
ADR 0090 accepted that this does not prove the artefact was committed.

In Brighter's smoke test of Crave (feature #4895, the Oracle trip store), requirements were
approved while `requirements.md` and the whole spec directory were untracked. The marker named a
commit that held none of what was approved. Later steps read the approved documents: design reads
the requirements, tasks read both, implementation reads all three, and `/spec:show-me` and reviews
compare against them. An approval whose output exists only in one working tree is lost to every
other clone, worktree and agent, and the sha cannot say what text was approved.

The owner's rule: a document may be written by hand or by a command, but the output of a step must
always be present for the steps after it.

## Decision

Step 7 of the sub-flow instructions, which every approver carries, commits what is approved before
it writes the marker:

1. The approved files are the paths in `{approved}`, the value the provenance line records: the
   last `approved-artefacts:` line of the sub-flow, or the step's artefacts. A name with no `/` is
   in the spec directory.
2. When `git rev-parse --verify --quiet HEAD` fails (outside a work tree, or no commits), there is
   nothing to commit against; the provenance sha is `unavailable`, as before.
3. Otherwise `git status --porcelain --untracked-files=all -- {approved files}`. Empty output
   means the approved files are committed, and the approver goes on.
4. Otherwise the approver shows the whole working tree's status with the approved files marked
   and asks: commit the approved files; commit them and the other changes listed; or cancel. The
   second option exists for files the sub-flow wrote that are not approved artefacts, such as the
   regenerated `docs/adr/index.md`.
5. It commits with `git add` by name, never a directory, and
   `git commit -m "docs: approve {step} of {spec}"`. On cancel, or if the commit fails, it prints
   `Not approved: {step}'s files are not committed.` and writes no marker.
6. Then it appends the provenance line, whose sha now names a commit holding the approved files.

The commit comes after the actions pass, because the `design` sub-flow edits the files it approves
(`/adr:accept` sets the status) and regenerates the index. `/adr:report-approval` no longer tells the
user to commit; it says the approver will.

The step stays numbered 7, so "go to step 7" and "the marker written by their step 7 only" still
hold.

## Consequences

### Positive

- An approved step's output is in the repository at the commit the marker names, so later steps,
  other worktrees and other agents can read it.
- The sha in a provenance line identifies the approved text.
- Hand-written documents need no separate step: the approver commits them.

### Negative

- Approval can now create a commit. Each approver grants `git status`, `git add` and
  `git commit`.
- The marker itself is written after the commit and stays uncommitted until the next commit, as
  before.
- Files that changed and are already tracked but are not approved artefacts are only offered, not
  detected as the sub-flow's own writes; the user chooses whether to include them.

### Risks and Mitigations

- **Risk: the user's unrelated work is swept into the approval commit.** Mitigation: the default
  option commits only the approved files, by name; other changes go in only when the user picks
  the option that lists them.
- **Risk: a pre-commit hook fails the commit.** Mitigation: the approver reports the failure and
  writes no marker, as for a failed sub-flow command.

## Alternatives Considered

- **Refuse to approve until the user commits.** Simpler, but it sends the user away to do by hand
  what the approver can do safely by name, and it fails the same way on the next attempt if
  forgotten.
- **Warn and approve anyway.** Leaves the gap ADR 0090 accepted, which the smoke test showed is
  not harmless.
- **Have each producer commit its document.** Producers write drafts that are revised several
  times before approval; approval is the moment the text is fixed, so it is where the commit
  belongs.

## References

- [0090 — approval sub-flows](0090-approval-sub-flows.md): the sub-flow instructions and the
  provenance line.
- `.claude/commands/spec/README.md` § *Running an approval sub-flow*: the canonical sub-flow instructions.
