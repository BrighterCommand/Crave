# The `.agent_instructions` contract

Crave's skills are generic. What they need to know about a project, such as how to run its tests or
how it names things, they read from the project's `.agent_instructions/` folder. A skill says "run
the tests the way `build_and_development.md` says"; it never says `dotnet test`. This folder defines
that contract: which files a project must have, and what each must answer.

`contract/` is outside `.claude/`, so this README is never installed.

## How the installer treats it

- `contract/agent_instructions/<file>.md` is the stub for `.agent_instructions/<file>.md`, and
  `contract/root/<file>.md` the stub for `<file>.md` at the repository's root: `AGENTS.md` and
  `CLAUDE.md` (Architecture 7 in `specs/PLAN.md`).
- `crave install` creates each contract file the project lacks, from its stub, and says so.
- The files are the project's: they are not among the lock's `files`, and install never overwrites
  one, even with `--force`.
- A stub may hold **Crave sections**, each a run of whole lines from `<!-- crave:begin <name> -->`
  to `<!-- crave:end <name> -->` (names are lowercase kebab-case). They are Crave's. The lock keeps
  a hash of each under `sections`, keyed by file and name, and `crave check` fails if one is edited
  or missing. Everything outside them is the project's and is never touched.
- In an *adopted* file (one with Crave markers, or a lock entry), install brings the Crave sections
  in line with the stub, with the rules it uses for whole files:
  - unedited since the last install: updated;
  - edited: a conflict, replaced only with `--force` (move the edit into project text instead);
  - new in Crave, or deleted by the project: inserted after the heading that precedes it in the
    stub, else after the Crave section that precedes it, else at the end;
  - dropped by Crave: removed if unedited, else a conflict.
  Malformed markers (no end, nested, repeated) stop the install, even with `--force`.
- A file with no markers and no lock entry is *not adopted*: install reports it and leaves it
  alone. Adopting it is a guided walk (Architecture 12 in `specs/PLAN.md`).
- A refused install (a conflict without `--force`) writes nothing: no stubs, no sections.
- `required_headings.txt` lists the headings skills cite. Install records every contract file, with
  its required headings, in the lock under `contract`. The project's check
  (`dotnet run .agents/crave/check.cs`) fails if a contract file is missing or lacks one.

Each stub starts with a note that marks it as a stub and lists, under each heading, the questions
the project must answer. Keep the headings: skills cite some of them by name (listed in
`required_headings.txt`), and `tests/contract_tests.cs` checks every stub has them.

## The files

| File | What it answers | Read by |
|---|---|---|
| `build_and_development.md` | How to build, run all tests, one project's tests and one test, collect coverage, run infrastructure tests, and start the development environment. § *Building the Solution*, § *Running Tests*. An optional § *Merge train* names the label that marks a pull request ready, the merge method, and the combined build and tests. | `spec:implement`, `bugfix:test`, `bugfix:verify`, `refactor:tidy-first`, `refactor:tidy-comments`, `pr:merge-train` |
| `known_flaky_tests.md` | The tests known to fail at random: name, failure signature, the paths each covers, and its tracking issue. § *Known flaky tests*. Crave sections, `about` and `flaky-format`, hold the rules and the table's header, because `merge_train.cs` reads the table by its columns; the project adds the rows. | `pr:merge-train` |
| `testing.md` | What a test is here, naming and layout, test doubles, integration tests and backend parity. § *TDD Style*, § *The review gear*. Crave sections hold the org's testing method: `tdd-gate`, `tdd-style`, `review-gear`, `test-scope`, `narrow-and-deep`, `production-path`, `no-internals-visible-to`, `exploratory-tests`, `test-doubles` and `waiting-for-background-work`. The project adds its framework, examples, existing doubles and integration tests. | `tdd:test-first`, `bugfix:test`, `spec:implement`, `spec:review`, `refactor:smells`, `refactor:tidy-comments`, `pr:merge-train` |
| `code_style.md` | Naming, layout, preferred language features, modularity, and structural/behavioural commits. | `tdd:test-first`, `spec:implement`, `spec:review`, `bugfix:test`, `refactor:smells`, `refactor:tidy-first` |
| `design_principles.md` | The design method, interfaces and extension points, visibility, domain types, and how strictly to read smells. | `adr`, `spec:design`, `spec:review`, `refactor:smells`, `refactor:tidy-comments` |
| `documentation.md` | API docs, comments, ADR rules and structure, diagrams, writing tone, licence headers. § *Comments in Code*, § *Architecture Decision Records*, § *ADR structure*, § *Diagrams in ADRs*. A Crave section, `comments-in-code`, holds the org's comment rules; the project adds its API documentation rules and any exceptions. | `adr`, `spec:design`, `spec:review`, `spec:show-me`, `spec:implement`, `bugfix:test`, `bugfix:verify`, `refactor:*`, `tdd:test-first` |
| `adr_frontmatter.md` | The ADR frontmatter schema, status rules, tag taxonomy and derived index. All of it is Crave sections, because the ADR skills and index generator depend on it, except the default author and the tag list. | `adr`, `adr:read_adr_metadata`, `adr:write_adr_metadata`, `spec:design` |
| `dependency_management.md` | How package versions are managed and when a dependency may be added. | No skill yet; agents working in the project |
| `project_structure.md` | The repository layout, test framework and supported targets. | No skill yet; agents working in the project |
| `skills_overview.md` | Which skills the project uses, its local skills, and where the rules each enforces live. | No skill yet; agents and contributors |

## The root files

| File | What it holds | Crave sections |
|---|---|---|
| `AGENTS.md` | The shared entry point for every agent. Codex and OpenCode read it; Claude Code reads it through `CLAUDE.md`. | `workflow`: the test-first gate, approvals, how a command in a spec artefact names a skill (`/a:b` is `a:b` in Claude Code, `a-b` elsewhere), and where project facts live. The project adds what the project is and what an agent must know beyond `.agent_instructions`. |
| `CLAUDE.md` | Claude Code's entry point. | `import-agents`: `@AGENTS.md`. The project adds notes only Claude Code needs. |

A project that already has either file, without Crave markers, is reported as not adopted and left
alone, like any other contract file. Moving its text into the template is an adoption walk.

A project may keep other files in `.agent_instructions/`. Brighter has `box_provisioning.md` and
`generated_tests.md`; they are not part of the contract, and no core skill may depend on them.
`tests/contract_tests.cs` fails if one does. A skill that needs such a fact reads a contract file,
which may point onward: `project_structure.md` says which files are generated.

