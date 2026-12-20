# The `.agent_instructions` contract

Crave's skills are generic. What they need to know about a project, such as how to run its tests or
how it names things, they read from the project's `.agent_instructions/` folder. A skill says "run
the tests the way `build_and_development.md` says"; it never says `dotnet test`. This folder defines
that contract: which files a project must have, and what each must answer.

`contract/` is outside `.claude/`, so this README is never installed.

## How the installer treats it

- `contract/agent_instructions/<file>.md` is the stub for `.agent_instructions/<file>.md`.
- `crave install` creates each contract file the project lacks, from its stub, and says so.
- It never touches one that exists, even with `--force`. The files are the project's: they are not
  in `.crave.lock`, and `crave check` ignores them.
- A refused install (a conflict without `--force`) creates no stubs.

Each stub starts with a note that marks it as a stub and lists, under each heading, the questions
the project must answer. Keep the headings: skills cite some of them by name, and
`tests/contract_tests.cs` checks those are present.

## The files

| File | What it answers | Read by |
|---|---|---|
| `build_and_development.md` | How to build, run all tests, run one test, run infrastructure tests, and start the development environment. | `bugfix:verify`, `refactor:tidy-comments`. Phase 2 routes `spec:implement`, `spec:ralph-implement`, `bugfix:fix` and `refactor:tidy-first` here too. |
| `testing.md` | What a test is here, naming and layout, test doubles, integration tests and backend parity. § *TDD Style*, § *The review gear*. | `tdd:test-first`, `bugfix:test`, `spec:implement`, `spec:ralph-implement`, `spec:review`, `refactor:smells`, `refactor:tidy-comments` |
| `code_style.md` | Naming, layout, preferred language features, modularity, and structural/behavioural commits. | `tdd:test-first`, `spec:implement`, `spec:ralph-implement`, `spec:review`, `bugfix:fix`, `refactor:smells`, `refactor:tidy-first` |
| `design_principles.md` | The design method, interfaces and extension points, visibility, domain types, and how strictly to read smells. | `adr`, `spec:design`, `spec:review`, `refactor:smells`, `refactor:tidy-comments` |
| `documentation.md` | API docs, comments, ADR rules and structure, diagrams, writing tone, licence headers. § *Comments in Code*, § *Architecture Decision Records*, § *ADR structure*, § *Diagrams in ADRs*. | `adr`, `spec:design`, `spec:review`, `spec:show-me`, `spec:implement`, `bugfix:fix`, `bugfix:verify`, `refactor:*`, `tdd:test-first` |
| `adr_frontmatter.md` | The ADR frontmatter schema, status rules, tag taxonomy and derived index. Its stub is mostly filled in, because the ADR scripts depend on the schema. | `adr`, `adr:read_adr_metadata`, `adr:write_adr_metadata`, `spec:design` |
| `dependency_management.md` | How package versions are managed and when a dependency may be added. | No skill yet; agents working in the project |
| `project_structure.md` | The repository layout, test framework and supported targets. | No skill yet; agents working in the project |
| `skills_overview.md` | Which skills the project uses, its local skills, and where the rules each enforces live. | No skill yet; agents and contributors |

A project may keep other files in `.agent_instructions/`. Brighter has `box_provisioning.md` and
`generated_tests.md`; they are not part of the contract, and no core skill may depend on them.
Today `refactor:smells` and `refactor:tidy-comments` still name `generated_tests.md`. Phase 2 moves
that out, and `tests/contract_tests.cs` lists it until then.
