---
name: crave-adopt
description: Walk a person through adopting a project's existing .agent_instructions files into Crave's templates, one file at a time (Crave maintainers, run from Crave)
argument-hint: --target <repo> [file.md ...]
---

# Adopt a project's contract files

You are helping a person adopt a project's existing `.agent_instructions` files into Crave's
templates (Architecture 12 in `specs/PLAN.md`). A template has **Crave sections**, between
`<!-- crave:begin <name> -->` and `<!-- crave:end <name> -->` lines, and the project's text around
them. Until a file is adopted, `crave install` leaves it alone and reports it as *not adopted*.
Adoption gives the file Crave's sections while keeping what the project already says.

This is a walk, not a batch job. You propose; the person decides. Do one file at a time, and do not
move to the next until they approve the current one.

This skill is Crave's own tool. It lives outside the directories the installer copies, so projects
never receive it. Run it from Crave's root.

## Arguments

```
$ARGUMENTS
```

`--target <repo>` is the project's checkout. Any `*.md` names limit the walk to those files;
otherwise walk every file that needs adoption.

## Rules

- **Never type a Crave section.** Start each proposal by copying Crave's template, and edit only
  outside the markers. Never change a marker line or anything between a pair.
- **Never drop the project's text without the person's say-so.** Text that has no home in the
  template is kept under its own heading. Text a Crave section now covers is flagged, not deleted.
- **Never use `--force`.** If `crave install` reports a conflict, the proposal is wrong; fix the
  proposal.
- **Work on a branch in the target.** For Brighter or Darker, that is a worktree or a scratch
  clone on a new branch, never their main checkout (see `AGENTS.md`). Commit only when the person
  approves, and ask before pushing or opening a pull request: those go to another repository.

## Steps

### 1. Preconditions

1. Crave's working tree is clean and its `HEAD` is what you mean to install: the installer
   installs `HEAD`, never uncommitted edits.
2. The target is a git repository on a branch other than its default branch, and
   `git -C <target> status --porcelain -- .agent_instructions` is empty.

If either fails, say what is wrong and stop.

### 2. Find the files that need adoption

A file needs adoption when all three hold:

- its template in `contract/agent_instructions/` has at least one `<!-- crave:begin` line;
- the project's `.agent_instructions/<file>` exists and has no `<!-- crave:begin` line;
- the target's `.crave.lock` has no entry for it under `sections`.

A missing file needs no adoption: install creates it from the template. List the files that need
adoption, with the Crave sections each template holds, and confirm the order with the person.

### 3. For each file: propose

1. Read the template and the project's file in full.
2. Copy the template over the project's file in the target, so its Crave sections are exact:
   `cp contract/agent_instructions/<file> <target>/.agent_instructions/<file>`. The project's
   original stays in git; read it with `git -C <target> show HEAD:.agent_instructions/<file>`.
3. Fill in the project's parts, editing only outside the markers:
   - Replace each stub question with the project's existing text that answers it, word for word
     where you can. Delete a question only when the original text answers it.
   - Remove the stub note at the top (the `> **Stub from Crave.**` block). An adopted file is the
     project's, not a stub.
   - Put original text that fits no template heading under its own heading, as close as possible
     to the related template section. Keep its original heading.
   - Keep every heading the template has, and the original's wording for anything only the
     project knows: names, commands, paths, tags.
4. Compare each Crave section with the original text on the same subject, and sort that original
   text into one of three groups:
   - **Covered**: the Crave section says the same. Propose dropping it from the project's text.
   - **Adds to it**: the original is stricter or says more, such as a project-specific rule.
     Propose keeping it as project text just after the Crave section.
   - **Contradicts it**: the original says something the Crave section does not allow. Do not
     resolve this yourself. Ask the person: the project's rule may be right, and then Crave's
     section must change in Crave (a separate pull request), not here.

### 4. For each file: walk it with the person

Show them:

- `git -C <target> diff -- .agent_instructions/<file>`;
- a table of the original passages from step 3.4: the passage (quoted briefly), the Crave
  section, the group, and what you propose;
- any original text you moved, and where it went.

Before you show it, check mechanically that no original text went missing. List every non-blank
line of the original that is not in the proposal, for example:

```bash
comm -23 <(git -C <target> show HEAD:.agent_instructions/<file> | grep -v '^\s*$' | sort -u) \
         <(grep -v '^\s*$' <target>/.agent_instructions/<file> | sort -u)
```

Every line it prints must belong to a passage you sorted as **covered**, or to text you reworded
on purpose and can point to. Text above the first heading is easy to miss.

Ask them to approve the file, or say what to change. Change it and show the diff again until they
approve. Do not go on to the next file until they do.

### 5. Verify

After every file is approved:

1. `dotnet run crave.cs -- install --target <target>`, without `--force`. Each adopted file must
   be recorded with **no Crave section change**. A conflict means a Crave section in a proposal is
   not exact: restore it from the template and repeat from step 4 for that file.
2. From the target's root: `dotnet run .agents/crave/check.cs`. It must pass.
3. Show `git -C <target> status --short`.

### 6. Hand over

Summarise, per file: the Crave sections it now holds, the original text dropped as covered, the
text kept as project additions, and any contradiction that needs a change in Crave. Then ask
whether to commit on the target's branch, and separately whether to push it and open a pull
request in the target's repository.
