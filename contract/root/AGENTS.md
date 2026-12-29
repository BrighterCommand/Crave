# AGENTS.md

> **Stub from Crave.** Crave created this file because the project had none. Text between
> `crave:begin` and `crave:end` markers is Crave's: Crave updates it on install, and the project
> check fails if it is edited. Everything else is the project's, and Crave never touches it. Answer
> the questions below, then delete them and this note.

Guidance for coding agents working in this repository. Codex and OpenCode read this file directly;
Claude Code reads it through `@AGENTS.md` in `CLAUDE.md`.

## How Work Is Done Here

<!-- crave:begin workflow -->
This repository uses Crave's workflows: specs (`/spec:*`), test-first development
(`/tdd:test-first`), bugfixes (`/bugfix:*`), ADRs (`/adr`), refactoring (`/refactor:*`) and merge
trains (`/pr:merge-train`).

- **Write every new test with `/tdd:test-first <behaviour>`**, and stop for approval once it fails
  for the right reason. The gate is armed by default: only `/spec:gear` disarms it, for one spec,
  and nothing else does. `.agent_instructions/testing.md` § *TDD Style* and § *The review gear*
  hold the rules.
- **Wait for explicit approval** before a spec moves to its next phase. Never assume it.
- **A command written in a spec artefact names a skill.** `/a:b`, as in
  `` **USE COMMAND**: `/tdd:test-first …` ``, is the skill `a:b` in Claude Code and `a-b` in
  OpenCode and Codex (`$a-b`). Load it before you act on the task.
- **Project facts live in `.agent_instructions/`**, not in the skills. Read what the task needs:
  `build_and_development.md` (build and test commands), `testing.md`, `code_style.md`,
  `design_principles.md`, `documentation.md`, `adr_frontmatter.md`, `dependency_management.md`,
  `project_structure.md` and `skills_overview.md`.
- **Crave's files are managed; change them in Crave.** The skills in `.claude/commands/` and the
  files in `.agents/crave/` that `.crave.lock` lists, and the text inside `crave:begin`/`crave:end`
  markers, come from <https://github.com/BrighterCommand/Crave>. Do not edit them here: a local
  edit fails the project check and blocks every later install until `--force` overwrites it,
  losing the edit. `.agents/crave/README.md` explains what Crave owns and how to update it.
<!-- crave:end workflow -->

## About This Project

- What is this project, and who uses it?
- What must an agent know that the `.agent_instructions` files do not say: gotchas, files never
  to edit, rules about the scope of a change?
