## Potentially Breaking

- **Runtime** — `ToTime` of a string with a timezone offset is now `null`, and `ConvertsToTime` of it `false`: a CQL
  Time has no timezone offset ("Only DateTime values may specify a timezone offset", Author's Guide), so such a string
  is not formatted correctly. The offset used to be dropped: `ToTime('T14:30:00.0+05:30')` and `ToTime('T14:30:00.0Z')`
  gave `@T14:30:00.000`. The public `CqlTime.TryParse` changes with the operator, and so does the conversion of a
  string to a `CqlTime` in `FhirTypeConverter`. Because CQL evaluation results change, this forces at least a MESO
  version bump ([versioning](../../versioning.md)).
  ([#2369](https://github.com/FirelyTeam/firely-cql-sdk/pull/2369),
  [#2368](https://github.com/FirelyTeam/firely-cql-sdk/issues/2368))
