# ADR Frontmatter Conventions

> **Stub from Crave.** This file is part of the `.agent_instructions` contract: Crave's skills read
> it for this project's own rules. Crave created it because the project had none. Most of it is
> Crave's, between `crave:begin` and `crave:end` markers, because Crave's ADR skills and index
> generator depend on it: Crave updates that text on install, and the project check fails if it is
> edited. Fill in the default author and the project's own tags, then delete this note. Keep the
> headings: skills cite them by name.

<!-- crave:begin about -->
This document defines the YAML frontmatter that every Architecture Decision Record (ADR) in
`docs/adr/` carries. It is the source of truth for the `read_adr_metadata` and
`write_adr_metadata` skills, for `/spec:design` and `/adr`, and for the generated index.
<!-- crave:end about -->

## Why frontmatter

<!-- crave:begin why -->
Agents (and people) need to find prior ADRs relevant to a new design without reading every ADR in
full. Grepping whole ADR bodies is expensive in tokens and pollutes context, especially with
superseded decisions. A small, structured metadata block at the top of each ADR lets a reader scan
`title`, `summary` and `tags` cheaply and decide which ADRs are worth opening.
<!-- crave:end why -->

## Schema

<!-- crave:begin schema -->
Frontmatter is a YAML block delimited by `---` fences, placed at the very top of the file, before
the `# N. Title` heading:

```yaml
---
id: 0007-retry-failed-requests
title: "Retry Failed Requests"
status: Accepted
author:
  - "A. Contributor"
created: 2026-01-15
summary: "Retries a failed request up to a configured limit with exponential backoff, and surfaces the last failure to the caller once the limit is reached."
tags:
  - "resilience"
  - "retry"
---

# 7. Retry Failed Requests

Date: 2026-01-15
...
```
<!-- crave:end schema -->

## Field reference

<!-- crave:begin field-reference -->
| Field     | Required | Type            | Notes |
|-----------|----------|-----------------|-------|
| `id`      | yes      | string          | **Stable identity = the filename stem** (name without `.md`), e.g. `0007-retry-failed-requests`. This is the unique key; see *Identity and numbering* below. |
| `title`   | yes      | string (quoted) | The ADR title. Use the H1 title text, without the leading `N.` number. |
| `status`  | yes      | enum            | One of `Proposed`, `Accepted`, `Deprecated`, `Superseded`. Mirrors the body `## Status`. See *Status* below. |
| `author`  | yes      | list of strings | Always list form, even for one author: `- "Name"`. Where no author is recorded, use the default author below. |
| `created` | yes      | date (ISO 8601) | `YYYY-MM-DD`. For existing ADRs use the body `Date:` line. |
| `summary` | yes      | string (quoted) | One or two sentences saying *what was decided*, not just the topic. An agent reads this to decide whether to open the full ADR. |
| `tags`    | yes      | list of strings | 1–4 topic tags drawn from the controlled vocabulary below. |
<!-- crave:end field-reference -->

**Default author:** *which name should an ADR with no recorded author carry (for example "Project
Team")?*

## Identity and numbering

<!-- crave:begin identity -->
The ADR **number is an ordering hint, not an identity.** Each branch picks `max+1` without locking,
so parallel branches can collide. Do **not** renumber: inbound references make renumbering costly.

- The **identity is the `id` field = the filename stem** (number + slug), which is unique.
- Tooling (`read_adr_metadata`, the generated index) keys off `id`, never the bare number.
- New ADRs take `max+1` as a number. A collision with a concurrent branch is acceptable.

When you refer to an ADR in prose or in `Related ADRs`, prefer the filename stem over the bare
number where ambiguity is possible.
<!-- crave:end identity -->

## Status

<!-- crave:begin status -->
Canonical values (Nygard's vocabulary):

- **Proposed**: drafted, not yet approved. New ADRs start here (set by `/spec:design` or `/adr`).
- **Accepted**: approved and in force. `/adr:accept`, run when `/spec:approve design` approves a
  design, flips `Proposed` to `Accepted` in both the frontmatter `status` and the body `## Status`.
- **Deprecated**: no longer in force, and *not* replaced by a specific ADR.
- **Superseded**: replaced by a *specific* later ADR. Set the older ADR's `status` to `Superseded`
  and add a `Superseded by` reference to the ADR that replaces it.

`read_adr_metadata` skips `Deprecated` and `Superseded` ADRs by default when surfacing prior art.
A later ADR that supersedes only a *section* of an older one leaves the older one `Accepted`; say so
in prose instead.
<!-- crave:end status -->

## Tag taxonomy (controlled vocabulary)

<!-- crave:begin tag-rules -->
Tags are lowercase kebab-case, quoted, 1–4 per ADR, drawn from this controlled vocabulary: Crave's
core tags below, and this project's own tags after them. Prefer the most specific tags that apply.
If no tag fits, propose an addition to the project's list rather than inventing an ad-hoc tag.

List tags as lines of backticked tags separated by commas, under a bold group name.
`/adr:regenerate-index` and `write_adr_metadata` check every ADR's tags against these lines with
`dotnet run .agents/crave/scripts/adr/adr_tags.cs`.
<!-- crave:end tag-rules -->

<!-- crave:begin tag-core -->
**Architecture & API**
`architecture`, `api-design`, `configuration`, `cqrs`, `di`, `lifetime`, `pipeline`

**Reliability & error handling**
`resilience`, `retry`, `circuit-breaker`, `error-handling`

**Concurrency & performance**
`concurrency`, `async`, `performance`, `memory`

**Observability**
`observability`, `otel`, `metrics`, `logging`, `tracing`

**Data & security**
`serialization`, `security`

**Process & tooling**
`meta`, `testing`
<!-- crave:end tag-core -->

*Which tags does this project need beyond the core list? Add them here, grouped the same way, for
example a group for each part of the domain.*

## Skills

<!-- crave:begin skills -->
- **`read_adr_metadata`** extracts frontmatter blocks cheaply and returns matching ADRs (`id`,
  `title`, `summary` and path), filtered by tag and status. `/spec:design` uses it to find prior
  art before drafting a new ADR.
- **`write_adr_metadata`** adds or updates a file's frontmatter and enforces the status rules (new
  is `Proposed`; supersession sets the old ADR to `Superseded`). It is idempotent.
<!-- crave:end skills -->

## Derived index

<!-- crave:begin derived-index -->
`docs/adr/index.md` is a table generated *from* the frontmatter (id, title, status, tags,
summary). It is a derived cache: never hand-edit it. The generated file carries a `DO NOT EDIT`
banner.

**Regenerate it after adding an ADR or changing any frontmatter** (status, tags, summary, title).
`/adr` and `/spec:approve` regenerate it through `/adr:regenerate-index`; by hand, run:

```bash
awk -f .claude/commands/adr/generate_adr_index.awk docs/adr/[0-9]*.md > docs/adr/index.md
```

The generator reads only the frontmatter block of each ADR, keys rows off `id`, and orders by
filename. It is deterministic: rerunning it with no ADR changes produces no diff, so a dirty
`index.md` after regeneration means an ADR's frontmatter actually changed.
<!-- crave:end derived-index -->
