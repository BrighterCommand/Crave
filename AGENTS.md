# Crave — guide for agents

Crave holds the agentic workflows shared by BrighterCommand repositories: specifications, TDD,
bugfixes, ADRs and refactoring. It installs them into projects such as Brighter and Darker, for
Claude Code, OpenCode and Codex.

## Start here

1. Read `PROMPT.md` if it exists. It is local working state, not committed (see below).
2. Read `specs/PLAN.md`. It holds the plan, the architecture and the decisions made so far, with
   their reasons. Markers: `[ ]` to do, `[~]` in progress, `[X]` done, `[!]` failed or deferred.

## Layout

| Path | What it is |
|---|---|
| `.claude/commands/` | The library's skills: what `crave install` copies into projects, with `.agents/crave/`. |
| `.agents/crave/scripts/<family>/`, `.agents/crave/flows/`, `.agents/crave/test-fixtures/` | The library's agent-neutral parts, also installed: scripts and their tests (`*.cs`, `*_tests.cs`), flow definitions, and the fixtures the tests read. |
| `docs/adr/` | ADRs about the tooling, moved from Brighter with their numbers kept. |
| `.claude/skills/` | Crave's own tools, such as `crave-adopt`. Claude Code loads them in Crave; the installer never copies them. |
| `.agents/crave/README.md` | The guide installed into each project: what Crave owns there, why its files must be changed in Crave, and how to update. `AGENTS.md`'s `workflow` section points to it. |
| `.agents/crave/check.cs` | The project check. Installed into each project, it checks files, Crave sections and the contract against `.crave.lock`; `crave check` runs Crave's copy. |
| `contract/` | The contract: a stub per `.agent_instructions` file (`contract/agent_instructions/`) and per root file, `AGENTS.md` and `CLAUDE.md` (`contract/root/`), what each must answer (`contract/README.md`) and the headings skills cite (`required_headings.txt`). The installer creates missing files and never overwrites them, apart from Crave sections. |
| `crave.cs` | The installer (`install`, `check`). |
| `released.txt` | Paths Crave has handed to projects. They stay in the project when Crave stops shipping them. |
| `tests/` | Crave's own tests. They are never installed. |
| `specs/` | `PLAN.md`, and later any specs for Crave itself. |

Claude Code also loads `.claude/commands` as live skills when working in Crave. Editing a command
changes both what Crave ships and what is running in your session.

## Build and test

Needs the .NET 10 SDK and git. Run everything from the repository root.

```bash
dotnet run tests/crave_tests.cs          # installer
dotnet run tests/use_command_tests.cs    # pins the /tdd:test-first line written into specs
dotnet run tests/contract_tests.cs       # every .agent_instructions file a skill names has a stub
dotnet run tests/references_tests.cs     # every repository path the library names exists
dotnet run crave.cs -- install --target <repo> [--force]
dotnet run crave.cs -- check --target <repo>   # runs .agents/crave/check.cs against <repo>
```

Most script tests under `.agents/crave/scripts/*/*_tests.cs` read Brighter's own files. To run them,
install into a Brighter checkout and run them from its root, which is what CI does
(`.github/workflows/script-tests.yml`). Locally, use a throwaway clone:

```bash
git clone --shared --no-checkout ../Brighter <scratch>
git -C <scratch> fetch -q https://github.com/BrighterCommand/Brighter master && git -C <scratch> checkout -q --detach FETCH_HEAD
dotnet run crave.cs -- install --target <scratch> --force
(cd <scratch> && dotnet run .agents/crave/scripts/spec/spec_text_tests.cs)
```

Fetch `master` from GitHub as shown: in the clone, `origin/master` is `../Brighter`'s local
`master`, which may be stale.

`show_me_facts_tests` fails four pinned-diff assertions under Apple's git and passes on Linux.
Treat CI as the reference.

## Rules

- **Tooling changes happen here.** Brighter's copy is frozen until cutover. Never edit
  `../Brighter` or `../Darker` directly: install into a scratch clone or a worktree on a branch.
- **`main` is protected.** Work on a branch and open a PR. Merge only when CI is green.
- **Merge history-carrying PRs with merge commits, never squash.** Crave's history includes the
  commits extracted from Brighter. A project's `.crave.lock` must name a Crave commit that stays
  on `main`.
- **Never change the names that skills write into spec artefacts.** Above all,
  `` **USE COMMAND**: `/tdd:test-first …` `` keeps that exact form, because specs move between
  agents and repositories. `tests/use_command_tests.cs` pins it.
- **Project facts go in the project's `.agent_instructions`, not in a skill.** A skill says "use
  the test command in `build_and_development.md`"; it does not say `dotnet test`.
- **Windows contributors use these repositories.** Keep text files LF in git, and don't assume a
  case-sensitive file system or a POSIX shell in anything a project runs.
- **Rewrite cross-references by script, never by hand**, and check each one resolves.
- New tooling ADRs go in `docs/adr/`, numbered above the highest tooling ADR (0097).

## PROMPT.md

`PROMPT.md` is listed in `.gitignore`. It holds what a fresh session needs that is not yet in
this file or a skill: the current branch and task, open PRs and waits, and lessons not yet written
down. Update it when work stops. Move anything that turns out to be lasting into `AGENTS.md`,
`specs/PLAN.md` or a skill. It is the same file the library's own skills use for session state
(`spec:gear`, `spec:ralph-implement`, `refactor:tidy-comments`), so they work here too.
