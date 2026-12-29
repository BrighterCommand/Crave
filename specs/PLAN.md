# Crave — Plan

Move the agentic workflows that live in Brighter (`.claude/commands`, `.agents/crave/flows`, their scripts,
fixtures and tooling ADRs, plus the `.agent_instructions` contract) into this repository, install
them into Brighter and Darker from here, and make them usable from Claude Code, OpenCode and Codex.

Markers: `[ ]` to do · `[~]` in progress · `[X]` done · `[!]` failed or deferred (say why on the line).

## Working layout

Crave is cloned alongside the repositories it serves: `../Brighter` (the source of the extraction)
and `../Darker`. Read them by relative path; edit them only in the install phases.

## Starting point (surveyed 2026-12-20)

- **Brighter**: 41 command files under `.claude/commands/{adr,bugfix,refactor,spec,tdd,test-infra}`
  (~820 KB of markdown), 3 flows in `.agents/crave/flows`, 7 C# file-based scripts with tests run via
  `dotnet run` (`resolve_route.cs`, `modules_measure.cs`, `modules_api_diff.cs`, `show_me_facts.cs`,
  `comment_census.cs`, `comment_only_check.cs`, `spec_text_tests.cs`), fixtures in
  `.agents/crave/test-fixtures`, and 11 files in `.agent_instructions`.
- **Darker**: an older subset — no `adr:accept` family, `refactor:modules-*`, `tidy-comments`,
  `spec:show-me`, `spec:route`, flows or scripts. Most shared files have drifted (e.g.
  `spec/README.md` differs by ~1,100 lines). Its `.agent_instructions` uses the same file names
  except `box_provisioning.md` and `generated_tests.md`.
- **Coupling to Brighter**: `refactor:modules-*` and `test-infra:run-tests` are heavily
  Brighter-specific; the rest is mostly generic. ~2,600 `/x:y` cross-references across commands,
  `.agent_instructions` and `docs/adr`. Script paths are hard-coded in command text and in
  `allowed-tools`. ~21 ADRs in Brighter's `docs/adr` are about the tooling, not Brighter (e.g. 0071
  TDD review gear, 0078 spec-family machine-readable forms, 0090 approval sub-flows, 0072 show-me).
- **Claude-only features in use**: `allowed-tools` frontmatter (41 files), `!` shell preambles (5),
  `$ARGUMENTS` (22), `ScheduleWakeup` (`ralph-implement`) and subagents (~17 files).

## Architecture

1. **Skills are the source; agent files are generated.** The canonical unit is an Agent Skill,
   `skills/<family>-<name>/SKILL.md` (e.g. `skills/spec-new/SKILL.md`), holding the workflow body.
   A build step generates, per agent:
   - **Claude Code** — `.claude/commands/<family>/<name>.md`: a thin shim keeping the Claude
     frontmatter (`allowed-tools`, `argument-hint`, `!` preamble) whose body says to follow the
     skill with `$ARGUMENTS`. `/spec:new` keeps working.
   - **OpenCode** — a `spec-new` command plus the skill.
   - **Codex** — the skill.
2. **References are rendered per agent.** Skill bodies write a neutral reference once; the build
   renders it for the running agent:
   - Claude: `/tdd:test-first`
   - OpenCode: "load skill `tdd-test-first`" (the model calls its `skill` tool; a plain-text
     `@tdd-test-first` is not an attachment) and `/spec-new` for a command at the start of a line
   - Codex: `$tdd-test-first`, or "load skill `tdd-test-first`" (see the Phase 0 spikes)
3. **Names written into spec artefacts never change.** Text a skill writes into a spec — above all
   the TEST task line `**USE COMMAND**: /tdd:test-first <behaviour>` — keeps the canonical Claude
   form for every agent, because a spec planned in one agent may be implemented in another, and 45
   existing Brighter specs already use it. The build leaves fenced artefact templates alone.
4. **Implement loads test-first explicitly.** Today `/spec:implement` and `/spec:ralph-implement`
   never mention `test-first`; it loads only because the model sees the `USE COMMAND` line. Crave
   adds an explicit step: for a task with `USE COMMAND: /a:b`, load that skill before anything else,
   rendered per agent (Claude: the Skill tool on the `/tdd:test-first` command; OpenCode: its
   `skill` tool; Codex: `$tdd-test-first`). Reading `SKILL.md` directly works as a fallback in
   any agent.
5. **Install by copying files in.** `crave install --target <repo> --agents claude,opencode,codex`
   copies generated files into the target repo, where they are committed, and writes `.crave.lock`
   (Crave commit + a checksum per file). A re-install refuses to overwrite a locally edited file and
   reports the drift. Contributors to Brighter/Darker do not need Crave. Not a Claude plugin: plugin
   commands are namespaced (`/crave:…`), which breaks `/spec:new`.
6. **`.agent_instructions` is a contract.** Fixed file names (`testing.md`, `code_style.md`,
   `build_and_development.md`, `documentation.md`, `design_principles.md`, `adr_frontmatter.md`,
   …), project-owned content. Crave ships a stub and a "what this file must answer" description for
   each, creates missing ones, and never overwrites an existing one. Skills refer to the contract
   ("use the test command in `build_and_development.md`") instead of hard-coding project facts.
   Project-specific commands (today only Brighter's `test-infra`) stay in the project; Crave hands
   them over through `released.txt` (see Phase 2).
7. **AGENTS.md is the shared entry point.** Codex and OpenCode read it; `CLAUDE.md` imports it with
   `@AGENTS.md` and adds Claude-only notes. Crave manages a block between `<!-- crave:begin -->` and
   `<!-- crave:end -->` (TDD review gear rules, skill-name mapping: "`/a:b` in a spec artefact names
   skill `a-b`").
8. **Scripts and permissions.** Scripts and their tests move to a neutral path (e.g.
   `.agents/crave/scripts/`); requires the .NET 10 SDK. Permission fragments are merged into
   `.claude/settings.json` and the OpenCode equivalent.
9. **Where agents differ, say so.** Steps that need `ScheduleWakeup` (`ralph-implement`) or
   subagents are marked per agent and print "not supported in this agent" rather than half-work.
10. **Two layers: Crave's library and each project's local skills.** A project keeps skills that
    only it needs. Brighter will grow more of these than Darker because its infrastructure is more
    complex: `test-infra` is the first. Crave owns what is in `.crave.lock`, with a checksum per
    file. Anything else is the project's, and the installer never touches it. Re-installing
    updates Crave's files freely; only a file the project edited needs `--force`. Movement
    between the layers is explicit, both ways:
    - **Release** (Crave → project): `released.txt` lists paths Crave has handed over. When Crave
      stops shipping one, the project keeps it and the lock forgets it.
    - **Harvest** (project → Crave): a local skill that proves useful elsewhere is generalised
      into Crave, which is the usual way a shared library grows. `harvested.txt` lists each
      harvested path with its source repo and commit. The next install takes those paths over
      without `--force` and reports them, while every other conflict stays protected.
    Ownership should become per skill, not per file. A skill is either Crave's or the project's,
    and Crave refuses to ship a skill family the project already has locally unless that family
    is harvested. Phase 4's build produces an explicit manifest of Crave's skills and the files
    each one generates. That makes the rule checkable, and lets a project opt out of a family.
11. **How Crave builds Crave is left open.** Whether Crave uses its own workflows (spec, TDD, ADR)
    to change itself, and which tools build and test it, emerges as we work rather than being
    decided up front. (When working in Crave, Claude Code already loads Crave's
    `.claude/commands`, so its own skills are live here.)
12. **Contract files are templates with Crave sections and project sections.** Some contract text
    is Crave's method, not the project's: the TDD gate in `testing.md`, the ADR schema in
    `adr_frontmatter.md`. Copied into each project, it would drift. So a contract file is a
    template in which Crave owns some sections and the project owns the rest.
    - **What goes where.** A Crave section holds only what an agent needs when no skill is
      running, for example "always use `/tdd:test-first`; the gate is armed by default", or a
      schema a script parses. What only a skill needs (the review-gear mechanics) stays in the
      skill. A skill that depends on a Crave section names the contract file it lives in, so the
      agent loads it. Keeping sections small keeps updates from colliding with project text.
    - **Markers and hashes.** A Crave section sits between `<!-- crave:begin <name> -->` and
      `<!-- crave:end <name> -->`; the name lets an update find it. Its sha256 (text normalised to
      LF, as for files) goes in `.crave.lock` under `sections`, keyed by file and name, not in the
      marker. The AGENTS.md block (Architecture 7) is a Crave section of the same kind.
    - **Install and update, per section, with the rules used for whole files.** Unchanged since
      the last install: replace it with Crave's version. Edited: a conflict, written only with
      `--force`; the message says to move the edit into a project section. New in Crave: insert
      it at the place the template gives (after a named heading), or at the end. Dropped by
      Crave: remove it if unedited. Deleted by the project: report it, and restore it on install.
      Project sections are never touched. No three-way merge is needed, because only Crave edits
      a Crave section. This is how Crave ships changes to its method, for example after a model
      update.
    - **Two levels of check.** Crave sections must be present and match the lock. In project
      sections, only the headings that skills cite must exist (`tests/contract_tests.cs` checks
      the templates; the project check below checks the project's files).
    - **A check the project runs itself.** The check is a C# file-based program installed into
      the project and recorded in its lock, for example `.agents/crave/check.cs`, run as
      `dotnet run .agents/crave/check.cs`. It reads only `.crave.lock` and the working tree, so a
      contributor or the project's CI needs no Crave checkout. It checks whole files, Crave
      sections and cited headings. `crave check` runs the installed program, so there is one
      implementation; Phase 5's CI check uses it.
    - **Adopting an existing file is a guided walk, not an install step.** Brighter's and
      Darker's contract files have no markers, and their text overlaps what Crave's sections
      will say. The installer cannot map prose onto sections; an agent working with a person can.
      Adoption starts from Crave's template, with its Crave sections in place, and proposes the
      project sections from what the existing file says today. It flags the existing text that
      a Crave section now covers, so the person decides what to drop. The person approves each
      file, and the result is committed in a reviewed PR. The adoption skill is Crave's own tool
      and is not installed into projects (for example `.claude/skills/crave-adopt/`, outside the
      directories the installer copies). Once a file is adopted, normal installs update it.

## Phase 0 — Decisions and spikes

- [X] Name: Crave. Repository `BrighterCommand/Crave` created.
- [X] Spike: does Claude Code also list skills from `.agents/skills/` (or `.claude/skills/`) so each
      workflow appears twice (`spec-new` and `/spec:new`)? Choose an install path that avoids it.
      *Result (Claude Code 2.1.353, tested):* `.claude/skills/` is listed, `.agents/skills/` is not.
      Claude's Skill tool can invoke a project command (`Skill("tdd:test-first", args)`), with
      `$ARGUMENTS` substituted. **Install path: `.agents/skills/<family>-<name>/`** — no duplicates,
      and Claude loads `/a:b` through the Skill tool against the command shim.
- [X] Spike: OpenCode — command naming for subfolders, `$ARGUMENTS` and `!` support in commands,
      skill discovery paths, `@skill-name` loading behaviour.
      *Result (OpenCode v2.5.1, tested):* skills are found in `.agents/skills/`, `.claude/skills/`,
      `.opencode/skills/` and `.opencode/skill/` (so never install to more than one). Commands come
      from `.opencode/commands/` or `.opencode/command/`, **not** `.claude/commands/`. A subfolder
      gives a slash name (`fam/cmd`), so generate flat files `.opencode/commands/spec-new.md` →
      `/spec-new`. `$ARGUMENTS` and `` !`cmd` `` expand; the last positional (`$1`) takes the rest of
      the arguments. Plain-text `@skill-name` is not an attachment, but the model then calls its
      `skill` tool with that id, so the rendered load step is "load skill `tdd-test-first`".
- [X] Spike: Codex — repo-scoped skill path and how a skill is named or invoked inline.
      *Result (codex-cli 0.179.0, tested; plus docs):* skills are found in `.agents/skills/` and
      `.codex/skills/` (never install to both), not `.claude/skills/`. The docs say the scan runs
      from the working directory up to the repo root. The name comes from frontmatter `name`, not
      the folder name, so keep the two equal. Both `$skill-name` and a plain-text "load skill
      `x`" work: in the second case the model reads `SKILL.md` itself. Custom prompts are deprecated,
      live only in `~/.codex/prompts` and are never repo-scoped, so Codex gets skills and no
      commands (`$ARGUMENTS` and `!` do not apply). AGENTS.md is read, but an `@file` import in it is
      **not** followed, so the Crave block must be written inline in AGENTS.md.
- [X] Decide where tooling ADRs live (proposal: Crave's `docs/adr`, with a pointer left in Brighter)
      and how ADRs that cite them by number are kept valid (keep numbers, or a mapping table).
      *Decided (2026-12-20):* they move to Crave's `docs/adr` and **keep their Brighter numbers**, so
      existing citations stay valid; Brighter keeps a pointer for each moved ADR. Crave's new ADRs
      take numbers above Brighter's highest tooling ADR, so the two sets never collide.
- [X] Decide the installer's language (proposal: a C# file-based app, like the existing scripts).
      *Decided (2026-12-20):* a C# file-based app run with `dotnet run`, tested the same way as the
      existing scripts.

## Phase 1 — Extract unchanged (Claude only)

- [X] Freeze tooling edits in Brighter until cutover (Phase 5). *In force since 2026-12-20.*
- [X] `git filter-repo` `.claude/commands`, `.agents/crave/flows`, `.agents/crave/test-fixtures` and the tooling
      ADRs from Brighter into Crave, keeping history.
      *Done (2026-12-20):* this is from Brighter `master` at `45b5c0597`: 574 commits and 872 files,
      every one identical to Brighter's. The scripts and their tests come with it, because they live
      in `.claude/commands/{spec,refactor}`. No file was renamed in from another path, so no history
      is lost. Tooling ADRs (14, not ~21): 0071 tdd-review-gear, 0072/0073/0077 show-me, 0078
      spec-family forms, 0089–0092 slips, routing and approvals, and 0093–0097 modules. 0065
      (ADR frontmatter) stays in Brighter: it governs Brighter's ADRs. Brighter already has
      duplicate numbers, and 0065 makes the filename slug the identity, so keeping numbers is safe.
- [X] Add a test pinning the TEST task template line (`**USE COMMAND**: /tdd:test-first …`) in
      `spec-tasks`.
      *Done:* `tests/use_command_tests.cs` pins the exact template line, the backtick form
      `` `/tdd:test-first …` `` (Brighter's specs use it 549 times), and that the command file
      exists. It lives outside `.claude/` so it is never installed. It was checked against three
      breakages: a renamed command, lost backticks and a deleted command file.
- [X] CI in Crave runs the script tests (`dotnet run …_tests.cs`).
      *Written:* `.github/workflows/script-tests.yml`. Five of the seven script tests read Brighter's
      own files (`src/`, `specs/`, product ADRs, `.gitignore`) or pinned commits in its history.
      So CI checks out Brighter at `BRIGHTER_REF` (`45b5c0597`) and copies Crave's tooling over
      it; locally that copy changes no file. Only `comment_census` and `comment_only_check` run
      standalone. Phase 2 should make the rest self-contained with fixtures.
      *CI result (PR #1):* all eight jobs pass on `ubuntu-latest`.
      *macOS only:* `show_me_facts_tests` fails 4 pinned-diff assertions under Apple git 2.50
      (303,867 bytes, against the 303,715 that Linux git gives). This is also true in Brighter.
      Rename, line-ending, diff-algorithm, attribute and text-conversion settings all leave it
      unchanged, so it is the git build, and the expectation stays as it is. Treat CI as the
      reference.
- [X] Installer: copy files, write `.crave.lock`, detect local edits.
      *Done:* `crave.cs`. Run it as `dotnet run crave.cs -- install --target <repo> [--force]` or
      `… check --target <repo>`. It installs the files under `.claude/{commands,flows,test-fixtures}`
      in Crave's HEAD commit, read from git objects, so uncommitted edits and line-ending settings
      never leak in. It plans every change first and writes nothing if any file would lose a local
      edit. It removes a file Crave dropped only if that file was not edited. The lock is stable
      JSON: commit, agents and a sha256 per file, with no timestamps. Exit codes: 0 ok, 1 drift,
      2 usage. `tests/crave_tests.cs` has 23 rows, checked against two broken versions of the
      installer.
      *Windows (we have Windows contributors):* hashes treat CRLF as LF in text files (no NUL in the
      first 8000 bytes, which is git's test), so a checkout with `* text=auto` and CRLF on disk
      matches the lock. The lock records the method (`"hash": "sha256, text normalised to LF"`),
      and the installer refuses a lock in any other format. Binary files are hashed byte for byte.
      Rehearsed on a Brighter clone with `core.autocrlf=true` (828 CRLF files): every file was
      adopted, only `.crave.lock` is new, and `check` passes. CI runs the installer tests and the
      Brighter install on `windows-latest` as well.
- [X] Install into Brighter. Pass: zero diff apart from `.crave.lock`.
      *Rehearsed:* on a fresh clone of Brighter `master` (`45b5c0597`) all 858 files were adopted
      unchanged, only `.crave.lock` is new, and `check` passes. CI repeats this in the
      `install-brighter` job, on Linux and on Windows with CRLF.
      *Installed (2026-12-20):* Brighter PR #4900 added only `.crave.lock`, from Crave `main` at
      `4ac1f5f`. It was merged into Brighter's `master` as `63d58bf`, which CI's upgrade job now uses. Crave's PRs #1 and #2 were merged with merge commits, which
      keeps the extracted history; never squash-merge history-carrying PRs.

## Phase 2 — Make the library generic

- [X] Split core skills from project-local ones (`test-infra`, `refactor:modules-*`); local ones stay
      in their project and are not installed by Crave.
      *Survey (2026-12-20):* only `test-infra` is project-local. It drives Brighter's own
      docker-compose files and transport test suites, and Darker has no infrastructure
      dependencies, so it needs none. `refactor:modules-*` is **core**: its method is general
      `.NET` (each `src/*/*.csproj` is a module), and every Brighter mention checked is a worked
      example in a template block. It is also tied into `spec/README.md`'s shared blocks,
      `spec_text_tests`, the route resolver and ADRs 0093–0097. Darker gets the whole refactoring
      family in Phase 3. `spec`, `adr`, `bugfix`, `tdd`, `smells`, `tidy-first` and `tidy-comments`
      are core.
      *Done:* `test-infra` is out of Crave and listed in `released.txt`. When Crave stops shipping a
      released file, `crave install` keeps it in the target and drops it from the lock, even if
      edited. `bugfix/verify.md` and `refactor/tidy-comments.md` now point at
      `build_and_development.md`, not `/test-infra:run-tests`. Rehearsed on Brighter's
      `crave/install`: both files updated, `test-infra` kept, a second install is a no-op, `check`
      passes, and the script tests pass (show-me: macOS only, as before). For Brighter's Phase 2
      install, Brighter's `build_and_development.md` should name `/test-infra:run-tests` as its
      command for infrastructure tests.
- [X] Write the stubs and the contract description for each `.agent_instructions` file, and teach
      the installer to create missing ones.
      *Done:* `contract/agent_instructions/` holds nine stubs (`adr_frontmatter`,
      `build_and_development`, `code_style`, `dependency_management`, `design_principles`,
      `documentation`, `project_structure`, `skills_overview`, `testing`), and `contract/README.md`
      says what each must answer and which skills read it. Brighter's `box_provisioning` and
      `generated_tests` are project-only. Each stub lists questions under the headings skills cite.
      `adr_frontmatter`'s stub is mostly filled in, because the ADR scripts depend on its schema.
      `crave install` creates a missing contract file and never touches an existing one, even with
      `--force`; contract files stay out of the lock. `tests/contract_tests.cs` checks that every
      file the library names has a stub and that cited headings exist. Rehearsed: an empty repo
      gets all nine, Brighter `master` and Darker get none, and Brighter's upgrade still needs no
      `--force`. CI now fails if the upgrade touches Brighter's `.agent_instructions`.
      *Next:* some contract content is Crave's method, not the project's (the TDD gate in
      `testing.md`, the ADR schema). Architecture 12 makes it Crave sections of the templates.
- [ ] Crave sections in contract files (Architecture 12). Do this before moving Brighter's rules
      into the contract, so the section boundaries exist first:
      - [X] Lock format: `sections`, keyed by file and section name. The reader still accepts a
            lock without it.
      - [X] Installer: install, update, conflict, insert, remove and restore Crave sections in a
            contract file; never touch project sections. Test rows for each.
            *Done:* 13 rows in `tests/crave_tests.cs` (42 in all). A file with no markers and no
            lock entry is reported as not adopted and left alone. Malformed markers stop the
            install even with `--force`. Line endings are kept: a CRLF file stays CRLF. `crave
            check` checks the locked sections for now; it moves into the project check next.
            `tests/contract_tests.cs` checks the stubs' markers are well formed.
      - [X] The project check, `.agents/crave/check.cs`, installed and locked; `crave check` runs
            it. It checks files, Crave sections and cited headings.
            *Done:* `crave check` runs Crave's copy, so the check has one implementation.
            `contract/required_headings.txt` lists the cited headings; install records them, and
            every contract file, under `contract` in the lock. `check.cs` repeats the hash and
            marker rules of `crave.cs` (file-based programs cannot share code); the installer rows
            that install and then check would fail if the two disagreed. Rehearsed: Brighter
            `master` passes from its own root; Darker fails, because its `documentation.md` has
            no *Comments in Code* section (Phase 3). CI runs Brighter's check from Brighter's root.
      - [X] Split the `testing.md` and `adr_frontmatter.md` templates into Crave sections and
            project sections; point the skills that depend on them at the file.
            *Done:* `testing.md` has `tdd-gate` and `review-gear`; the characterisation rules
            stay in `tdd:test-first` and `spec:implement`, which need them only while running.
            `adr_frontmatter.md` is Crave sections throughout, except the default author and the
            tag list. The skills that depend on them already name the file, so no skill changed.
            Rehearsed: a new repo gets 11 locked sections and its check passes; Brighter's two
            files are reported as not adopted and left alone until the adoption walk.
      - [X] The adoption skill: from Crave's template, propose project sections from a project's
            existing file and flag text a Crave section now covers.
            *Done:* `.claude/skills/crave-adopt/SKILL.md`, run from Crave as `/crave-adopt
            --target <repo>`. It copies the template first and edits only outside the markers, so
            Crave sections are exact; a plain `crave install` then verifies them, because a
            differing section is a conflict. Original text is sorted against each Crave section
            as covered, adds to it, or contradicts it; a contradiction goes back to the person
            and may need a change in Crave. Rehearsed mechanically on Brighter: both files adopt
            with no section change and the check passes; an altered section is refused.
      - [X] Walk Brighter's adoption of `testing.md` and `adr_frontmatter.md` with the user.
            *Done:* Brighter PR #4916, merged as `7752167b9`. Brighter `master` matches Crave
            `main`: install is a no-op, its check passes, and all 145 ADRs pass `adr_tags`.
- [ ] Replace Brighter-specific text with references to `.agent_instructions`.
      *From the survey:* (1) Brighter rules written into core commands move to `.agent_instructions`:
      the "Brighter-specific" sections of `spec/review.md` (real databases in integration tests,
      cross-backend parity), backend parity in `bugfix/fix.md`, "Brighter Calibration" in
      `refactor/smells.md`, and "Brighter's comment rules" in `refactor/tidy-comments.md`.
      (2) `dotnet test --filter …` in `spec/implement.md`, `spec/ralph-implement.md`, `bugfix/fix.md`
      and `refactor/tidy-first.md` becomes a reference to `build_and_development.md`.
      (3) Brighter-flavoured examples and wording (Kafka DLQ specs, `KafkaConsumer`, "for the Brighter
      project", the Paramore worked examples in the `modules` template blocks) become neutral,
      by script, keeping `spec_text_tests`' copies in step.
      *(3) done:* one replacement table, applied by script to every `.md` under
      `.claude/commands` and `.agents/crave/flows`, so the copied template blocks stay identical: the
      `Paramore.Brighter` prefix becomes `Acme.Shop` (with `ShopTargetFrameworks` and `Shop.snk`),
      the Kafka dead-letter-queue example becomes an order dead-letter queue (`OrderConsumer`,
      `specs/0001-order-dead-letter-queue/`), "Brighter's X" becomes "the project's X", and the ADR
      default author comes from `adr_frontmatter.md`. The scripts' own tests still read Brighter.
      *(1) done:* the skills cite the contract instead. `spec/review.md` checks TDD compliance,
      doubles and integration tests against `testing.md`'s Crave sections, conventions against
      `code_style.md` and `documentation.md`, and backend parity against `testing.md` §
      *Integration Tests*; `bugfix/fix.md` takes its parity list from there too. The five skills
      that listed Brighter's test conventions (`tdd/test-first`, `tdd/README`, `spec/implement`,
      `spec/ralph-implement`, `spec/gear`) point at `testing.md`, where Brighter keeps them under
      *The review gear*. `refactor/smells.md` keeps a calibration that follows from Crave's
      method (documentation comments, honest widening, `InternalsVisibleTo`) and reads the rest
      from `design_principles.md`. `refactor/tidy-comments.md` cites the `comments-in-code`
      section. Generated files are named by `project_structure.md` (a new stub question), so no
      skill names `generated_tests.md` and `contract_tests`' project-only list is empty. Brighter
      moves its part into its own files: backend parity and identifier case into `testing.md`,
      its smells calibration into `design_principles.md`, a pointer to `generated_tests.md` into
      `project_structure.md` (Brighter PR #4917).
      *(4) left, found in the smoke test:* `tdd/test-first.md`'s GREEN phase lists Brighter's code
      rules (MIT licence header, "support both sync and async I/O", nullable, Responsibility
      Driven Design), and its I/O-substitution rule and `bugfix/test.md`'s RED step name
      `InMemory*` doubles. They move to `code_style.md` and `testing.md` (a Crave section where
      the rule is the org's, the project's text where it is not), and the skills cite the files.
      Sweep the other skills for the same.
      *(2) done:* no core skill names `dotnet test` or `dotnet build`. `spec/implement`,
      `spec/ralph-implement`, `bugfix/fix`, `bugfix/verify`, `refactor/tidy-first`,
      `refactor/tidy-comments`, `refactor/README` and `tdd/README` (coverage) cite
      `build_and_development.md` § *Building the Solution* and § *Running Tests*, which become
      required headings; Brighter and Darker already have both. The stub asks for a coverage
      command too.
- [X] ADR tags: a shared core vocabulary and a mechanical check (found in Brighter's adoption
      walk). *Done:* a `tag-core` Crave section in the `adr_frontmatter.md` template holds the 23
      tags Brighter and Darker share, plus `security`; each project lists its own tags after it.
      `.agents/crave/scripts/adr/adr_tags.cs` checks every ADR has 1–4 tags, none repeated, all in the
      vocabulary (lines of backticked tags under `## Tag taxonomy`). `write_adr_metadata` requires
      it to pass; `/adr:regenerate-index` reports problems as a warning and still rebuilds the
      index. Darker's 29 ADRs pass. Brighter's 145 have five problems for its adoption to settle:
      no tags in `0058-outbox-circuit-breaker-trip-logging`, and `dependency injection`, `scope`,
      `service-activator` and `gcp` outside its list.
- [X] The org's comment rules become a Crave section, `comments-in-code`, of the `documentation.md`
      template (the user's decision: they are the org's method, not Brighter's). The text is
      Brighter's *Comments in Code*, with the requirement for XML docs left to the project's *API
      Documentation*. `/refactor:tidy-comments` and `/spec:review` then cite the section instead of
      restating Brighter's rules. Brighter adopts `documentation.md` with a later walk.
- [X] Move scripts to the neutral path; rewrite references and `allowed-tools` with a script, and
      check every reference resolves to a real skill or file.
      *Done:* `git mv` keeps history. Scripts and their tests are in
      `.agents/crave/scripts/<family>/`; flows and fixtures moved too (the user's decision), to
      `.agents/crave/flows/` and `.agents/crave/test-fixtures/`. One rewrite table, applied by
      script, updated the skills, `allowed-tools`, the scripts' default paths, the fixtures'
      expected output, CI, `AGENTS.md`, `contract/`, this plan and the tooling ADRs (also the
      user's decision). `tests/references_tests.cs` checks that every `.claude/…` or `.agents/…`
      path the library, ADRs and CI name exists; `contract_tests` now scans `.agents/crave` too.
      Brighter's finished specs keep the old paths as history. Its `.claude/settings.json`
      allowlist names the scripts, so the Brighter install PR updates it.
- [X] Add the explicit "load the `USE COMMAND` skill" step to `spec-implement` and
      `spec-ralph-implement`.
      *Done:* `/spec:implement` Step 4 opens with *Load the task's command first*;
      `/spec:ralph-implement` passes the same instruction to its sub-agent (item 4 of the prompt),
      in `review-after`. Both name the form per agent (Skill tool `a:b`, OpenCode `a-b`, Codex
      `$a-b`) and fall back to reading the skill's file. Until Phase 4 generates per-agent files,
      the rendering is listed rather than chosen at install.
- [X] Add the managed AGENTS.md block and the `CLAUDE.md` → `@AGENTS.md` import.
      *Done:* `contract/root/` holds templates for `AGENTS.md` (Crave section `workflow`: the
      test-first gate, approvals, the `/a:b` → `a:b` / `a-b` skill-name mapping, where project
      facts live) and `CLAUDE.md` (Crave section `import-agents`: `@AGENTS.md`). The installer
      treats them as contract files at the root: it creates them when missing, keeps their Crave
      sections current once adopted, and reports an unmarked existing file as not adopted.
      Brighter and Darker both have a `CLAUDE.md`, and Brighter an `AGENTS.md`, so each adopts
      them with a walk; Brighter's `CLAUDE.md` holds the gate and gear text the `workflow`
      section and `testing.md` now cover.
- [~] Install into Brighter; review the diff. Smoke test one spec end to end and one bugfix end to
      end.
      *Installed:* Brighter PR #4918 (`498d96ed1`, Crave `abb0147`); the check passes and a
      reinstall is a no-op. Later installs, each its own Brighter PR: #4929 (`90653fc`), #4942
      (`48890a5`), #4956 (`c26da20`). The smoke test is real work, each in a worktree: bug #4851
      (done, Brighter #4923), bug #4847 on the revised bugfix flow (done, Brighter #4928), and
      feature #4895 (Oracle trip store, spec `0042`: requirements and design approved, tasks
      drafted; implementation next). The step is done when #4895 has been implemented.
      *Fixes it found:*
      - Bugfix: `/bugfix:test` takes the approved test through to the fix, `/bugfix:fix` is
        retired, and `/bugfix:verify` commits the bug's record (Crave #21); `/bugfix:triage` and
        `/bugfix:confirm` must hand off to the `Plan` sub-agent (#22); the skills read only the
        current bug's markers (#28).
      - Spec: `/spec:revise` works a review's findings and always runs the contradiction check, a
        tool rather than a route step (#24); approval commits the approved files (#25, ADR 0098
        amends 0090); one implementation driver (#30, ADR 0099, below); `/spec:tasks` emits
        `CHARACTERISE` (RED through a `🔁 RED mutation:` bullet), `GENERATE` (re-render to
        confirm) and `GENERATE + IMPLEMENT` (a generated suite drives a new backend, the owner's
        preferred process), and `/spec:review` and `/spec:show-me` know all three (#31, ADR 0100).
      - Installer and guide: `.agents/crave/README.md`, installed into each project, and the
        AGENTS.md `workflow` bullet against editing Crave's files (#26); the installer defaults
        its source to its own repository and refuses a non-Crave source or a target that is the
        source (#27).
      - Practice: install Crave into a project through its own PR, never as a commit on a
        feature branch; to give a running feature session new skills, install into its
        worktree uncommitted.

- [ ] Bug records with metadata, like ADRs (the user's idea, from the smoke test). Brighter has
      105 `bugfixes/*/bugfix.md`, with a free-text Status that has drifted (79 `Verified`, 10
      `Fixed`, about ten variants), and nothing lets triage find earlier bugs in the same area.
      Proposal, to settle in design:
      - `bugfix.md` frontmatter: status from a fixed set (`Triaged`, `Confirmed`, `Tested`,
        `Fixed`, `Verified`), the issue, area or tags (perhaps the ADR tag vocabulary), and a
        one-line root cause. The bugfix skills write it; a caveat such as "verified locally"
        goes in the body.
      - A metadata reader, like `adr:read_adr_metadata`, that `/bugfix:triage` uses for prior
        art and `/bugfix:status` uses instead of reading every record.
      - A script to backfill existing records, run in each project's adoption.
      - No committed index file at first: the ADR index has to be regenerated and conflicts in
        PRs. Add one later if people want to browse it.
      *Also from the smoke test:* parallel branches pick the same number (bugs #4851 and #4847
      are both `bugfixes/0079-*`; Brighter's specs have two `0039` and two `0041`), so naming or
      numbering must allow for it. A guard in `spec:new` alone cannot see other branches.

- [~] One implementation driver (the user's idea, from the smoke test; ADR 0099, Accepted,
      amends 0071). With the gear deciding the gate, `/spec:implement` and
      `/spec:ralph-implement` differ only in how far a run goes and how it executes. Merge them:
      `/spec:implement [task-number] [--batch N | phase | all]`, default one task; the gear,
      resolved per task, runs a `review-before` task inline and gated and a `review-after` task
      unattended through a fresh `sonnet` sub-agent (ralph's dispatch table, result format,
      leftover-mutation check, `[!]`-and-go-on). Stops: `RALPH_STOP`, the batch's end, all done,
      K failures (replacing the turns and budget bounds). A downshift mid-batch makes the next
      task wait at the gate. `/spec:ralph-implement` becomes a pointer.
      *Steps (1) and (2) done in Crave PR #30*, which also dropped `/spec:implement`'s
      `--review-before` / `--review-after` flags: the gear is set only with `/spec:gear` (the
      user's decision). Steps: (1) accept ADR 0099; (2) move ralph's machinery into
      `implement.md`, add `--batch`, turn `ralph-implement.md` into a pointer, update `gear.md`, `approve.md`'s design advice,
      `spec/README.md`, `tdd/*` and `refactor/README.md`; resolver unchanged, so
      `unattended_driver` still names the pointer; (3) later, the resolver sets
      `unattended_driver` to `null`, the routing fixtures are regenerated, and the
      `Unattended:` clause leaves the next-step template in every copy.

- [~] `/pr:merge-train` (issue #29; ADR 0101): plan, order and merge a batch of done PRs, rerunning
      past known flakes only. The script `merge_train.cs` decides (`plan`, `conflicts`, `flakes`);
      the command acts, behind an approval gate. The user's decisions: known flakes are a contract
      file (`known_flaky_tests.md`, table format a Crave section); the ready label, merge method
      and combined build are project facts in an optional `build_and_development.md` § *Merge
      train*; the namespace is `pr:`. Next: install into Brighter, which then gets the stub, and
      fill Brighter's list and § *Merge train* in an adoption walk; then run a real train.

- [ ] Harvesting (Architecture 10): `harvested.txt`, the installer's takeover of harvested paths,
      and `crave harvest --from <repo> <path>`, which copies files into Crave and records where
      they came from. Build it when the first local skill is ready to harvest, so its needs
      shape it.

## Phase 3 — Adopt in Darker

- [ ] Sort Darker's drift into local customisations (move into Darker's `.agent_instructions`) and
      staleness (drop). Darker's `documentation.md` lacks *Comments in Code*, which skills cite;
      the project check reports it. Adopting the template supplies it, with the
      `comments-in-code` Crave section.
- [ ] Install. Check Darker's in-flight specs and bugfixes still resolve (route resolver and flows
      are new to Darker).

## Phase 4 — Support more agents

- [ ] Explicit manifest of Crave's skills and the files each generates (Architecture 10). The
      installer refuses to ship a skill family the project already has locally unless it is
      harvested, and lets a project opt out of a family.
- [ ] Restructure into `skills/` plus generated shims; render references per agent; keep artefact
      templates canonical (test: generated `spec-tasks` emits `/tdd:test-first` for every agent).
- [ ] Generate OpenCode and Codex outputs and the per-agent "not supported" notes.
- [ ] Re-install into Brighter and Darker.
- [ ] Smoke test in OpenCode and Codex: `spec-new` → `spec-requirements`; `tdd-test-first` stops at
      the approval gate; `spec-implement` on a fixture spec loads `tdd-test-first` (gate fires).

## Phase 5 — Cutover

- [ ] CI check in Brighter and Darker: fail when installed files do not match `.crave.lock`, so
      tooling edits happen only in Crave.
- [ ] Update CONTRIBUTING and AGENTIC_CODING in both repos; lift the freeze.

## Risks

- **In-flight work.** Brighter has live specs and bugfixes; changing the tooling under them is risky.
  Hence the freeze and the zero-diff Phase 1.
- **~2,600 cross-references.** Rewrite them by script, never by hand, and verify each resolves.
- **Names written into specs must stay stable.** Changing `/tdd:test-first` in the template, or
  letting rendering reach it, silently breaks test-first loading in existing and cross-agent specs.
- **ADR numbering.** Moving tooling ADRs breaks citations by number unless numbers are kept or
  mapped.
