## Potentially Breaking

- **CQL to ELM translation and runtime** — A DateTime that stops at the day keeps the timezone offset written on it,
  and a comparison that asks for no precision (`=`, `!=`, `~`, `<`, `<=`, `>`, `>=`, `same as`, `before`, `after`)
  normalizes the offsets of two such values: "When comparing DateTime values with different timezone offsets,
  implementations should normalize to the timezone offset of the evaluation request timestamp, but only when the
  comparison precision is hours, minutes, seconds, or milliseconds" (CQL 1.5.3, Author's Guide, Comparing Dates and
  Times), and a comparison without a precision is one to the millisecond. This changes CQL evaluation results:
  - `@2026-01-01T+12:00 = @2025-12-31T-12:00` is `true` (it was `false`): both days start at the same instant.
  - `@2026-01-01T+12:00 = @2026-01-01T-12:00` is `false` (it was `true`).
  - `timezoneoffset from @2026-01-01T+05:30` is `5.5` (it was the offset of the evaluation request).

  A comparison that asks for the day or coarser still compares the dates as written:
  `@2026-01-01T+12:00 same day as @2025-12-31T-12:00` is `false`. The two values are compared at UTC, so for days that
  neither start at the same instant nor lie whole days apart the result can differ from the one at the offset of the
  evaluation request. The ELM of such a literal now has a `timezoneOffset`; regenerate ELM to get the new results.
  Because CQL evaluation results change, this forces at least a MESO version bump ([versioning](../../versioning.md)).
  ([#2416](https://github.com/FirelyTeam/firely-cql-sdk/pull/2416),
  [#2415](https://github.com/FirelyTeam/firely-cql-sdk/issues/2415))
