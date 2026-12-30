## Potentially Breaking

- **Runtime** — the `Date` and `Time` operators signal an error for components that do not form a value, as `DateTime`
  already does: a `CqlException<CqlInvalidDateTimeComponentsError>`. This changes CQL evaluation results from a value to
  an error in two cases:
  - A component given below one that is null. `Date(2012, null, 1)` gave a value that printed as `2012` and still
    held the day, and `Time(12, null, 0, 0)` one that printed as `T12` and still held the second and millisecond.
  - A `Time` component out of range. `Time(24, 0, 0, 0)` gave `T24:00:00.000`, and `Time(12, 75)` gave `T12:75`.

  A null first component still gives null, and null components after the last one given still give a value of that
  precision. The public `CqlDate` and `CqlTime` constructors are unchanged.
  ([#2381](https://github.com/FirelyTeam/firely-cql-sdk/pull/2381),
  [#1942](https://github.com/FirelyTeam/firely-cql-sdk/issues/1942))
