---
allowed-tools: Read
description: Retired — unattended implementation is now /spec:implement --review-after --batch …
argument-hint: [count]
---

## Your Task

`/spec:ralph-implement` is retired ([ADR 0099](../../../docs/adr/0099-one-implementation-driver.md)).
`/spec:implement` is the one driver of `tasks.md`: the review gear decides, per task, whether it
runs gated or unattended, and `--batch` decides how far a run goes.

Tell the user the command to run instead, and do nothing else:

- With a `count` argument N: `/spec:implement --review-after --batch N`
- Without one: `/spec:implement --review-after --batch all`

If the gear is already `review-after` (`specs/{current-spec}/.current-gear`), the
`--review-after` flag can be left out. `RALPH_STOP` still stops an unattended run.
