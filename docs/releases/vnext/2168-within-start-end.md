## Potentially Breaking

- **CQL to ELM translation** — in `X within Q of start B` and `X within Q of end B`, the start or end of `B` is now
  taken as the reference translator takes it, and is a point, so the closed form carries the `and B is not null` guard
  of a point: `In(X, Interval[Start(B) - Q, Start(B) + Q]) and not IsNull(Start(B))`. When that start or end is null,
  the phrase used to be true, since membership reads null closed boundaries as unbounded; it is now false. The
  `properly` form is unchanged. A choice-typed `B` with an interval alternative, such as
  `MedicationAdministration.effective`, used to be taken as a point with `start` / `end` ignored; its start or end is
  now that of its interval alternative, as `start of` gives it, so a value of another alternative makes the closed
  form false. `start` / `end` applied to a point, as in `X within 3 days of start @2020-01-01`, is now reported
  (`Could not resolve call to operator Start with signature (Date)`) instead of being silently ignored.
  ([#1749](https://github.com/FirelyTeam/firely-cql-sdk/issues/1749), [#2168](https://github.com/FirelyTeam/firely-cql-sdk/pull/2168))
