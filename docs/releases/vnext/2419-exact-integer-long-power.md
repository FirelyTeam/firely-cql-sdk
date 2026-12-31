## Potentially Breaking

- **Runtime** — `Power` on Integer and Long operands with an exponent of zero or more is computed in whole numbers.
  A result of more than 15 digits is exact: `2L^62L` is `4611686018427387904`, where it was `4611686018427390000`.
  A result outside the range of the operand type is `null` with the overflow warning, as CQL 1.5.3 asks for a
  result that cannot be represented: `2^31`, `10^10` and `2L^64L` are `null`, where they were a large Decimal.
  Write the operands as Decimals, as in `10.0^10.0`, to keep such a result. A negative exponent still gives a
  Decimal, and the result type of `Power` does not change. This changes CQL evaluation results; the generated C#
  is unchanged. Because CQL evaluation results change, this forces at least a MESO version bump
  ([docs/versioning.md](../../versioning.md))
  ([#2419](https://github.com/FirelyTeam/firely-cql-sdk/pull/2419),
  [#2418](https://github.com/FirelyTeam/firely-cql-sdk/issues/2418)).
