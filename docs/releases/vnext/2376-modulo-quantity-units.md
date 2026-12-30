## Potentially Breaking

- **Runtime** — `mod` on two quantities with different commensurable units returns the remainder in the more granular
  of the two units, as `+` and `-` return their results. It used to return it in the unit of the left operand:
  `1.0 'm' mod 30.0 'cm'` is `10.0 'cm'` (it was `0.1 'm'`). The amount is the same; only the unit it is written in
  changes. `mod` of a quantity by a plain number returns the remainder in the unit of the quantity: `10.0 'g' mod 3` is
  `1.0 'g'` (it was null). Because CQL evaluation results change, this forces at least a MESO version bump
  ([versioning](../../versioning.md)).
  ([#2376](https://github.com/FirelyTeam/firely-cql-sdk/pull/2376),
  [#2375](https://github.com/FirelyTeam/firely-cql-sdk/issues/2375))
