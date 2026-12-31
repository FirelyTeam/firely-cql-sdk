## Potentially Breaking

- **Runtime** — `Power` and `Exp` give `null` with the overflow warning for a result so close to zero that it was
  computed as exactly zero: `2.0 ^ -1100.0`, `2 ^ ToLong(minimum Integer)` and `Exp(-1000)` are `null`, where they
  were `0`. A power of zero stays zero: `0.0 ^ 2.5` is `0.0`. `Ln` and `Log` give `null` in the same way for an
  argument that is not 1 but too close to 1 for the computation to tell, and Decimal `Multiply` and `Divide` keep
  giving `null` for a product or quotient of operands that are not zero that rounds to zero. Because CQL evaluation results change, this forces at
  least a MESO version bump ([docs/versioning.md](../../versioning.md))
  ([#2425](https://github.com/FirelyTeam/firely-cql-sdk/issues/2425),
  [#2428](https://github.com/FirelyTeam/firely-cql-sdk/pull/2428)).
