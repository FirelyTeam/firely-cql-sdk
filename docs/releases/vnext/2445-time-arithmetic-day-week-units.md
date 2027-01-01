## Potentially Breaking

- **Runtime** — Adding or subtracting a quantity in days or weeks to a Time signals an error, as months and years
  already do: `@T10:00 + 1 day` throws `CqlUnsupportedTemporalUnitError` (it was null). A Time takes only hours,
  minutes, seconds and milliseconds. The timing phrases that move a Time by such a quantity, such as
  `@T10:00 within 1 day of @T12:00`, signal the same error. Because CQL evaluation results change, this forces at
  least a MESO version bump ([versioning](../../versioning.md)).
  ([#2445](https://github.com/FirelyTeam/firely-cql-sdk/pull/2445),
  [#2443](https://github.com/FirelyTeam/firely-cql-sdk/issues/2443))
