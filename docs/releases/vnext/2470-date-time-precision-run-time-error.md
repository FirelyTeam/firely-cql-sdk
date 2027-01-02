## Potentially Breaking

- **Runtime** — A precision that a Date or a Time does not have signals an error when evaluated:
  `CqlException<CqlUnsupportedTemporalPrecisionError>`, a new public `ICqlEvaluationError` with the precision and the
  type. `component from`, `difference` and `duration` take year, month and day on a Date (weeks as well for
  difference and duration) and hour, minute, second and millisecond on a Time. The translator already rejects any other
  precision, so this changes ELM that comes from another translator: `year from` a Time gave `null`, a difference
  or duration in days between two Times gave `0`, and a difference in hours between two Dates gave `24`. The
  precision comparisons on a Date or a Time (`same day as` on two Times) threw `System.ArgumentException` and now
  signal the same error, also from `CqlDate.CompareToValue` and `CqlTime.CompareToValue`. Because an expression that
  gave a value now stops the evaluation, this forces at least a MESO version bump
  ([docs/versioning.md](../../versioning.md))
  ([#2468](https://github.com/FirelyTeam/firely-cql-sdk/issues/2468),
  [#2470](https://github.com/FirelyTeam/firely-cql-sdk/pull/2470)).
