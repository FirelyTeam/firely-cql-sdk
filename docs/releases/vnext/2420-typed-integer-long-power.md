## Potentially Breaking

- **CQL to ELM translation, code generator and runtime** — `Power` on Integer and Long operands has the result type
  of CQL 1.5.3 when the exponent is a constant of zero or more: `2^3` is the Integer `8` and `2L^62L` is the Long
  `4611686018427387904`, where both were Decimals. The result is `null` with the overflow warning when it is
  outside the range of that type, as before. A constant is a literal, `minimum` or `maximum`, or one of these
  converted to Long. With any other exponent, such as a negative literal or a reference to a definition, the
  translator writes a Decimal power over the operands converted to Decimal, so `2^-2` and `2^N` with `N` of `-2`
  stay `0.25`. An expression that used the Decimal result of a power with a constant exponent now gets an Integer
  or a Long: `2^3 / 2` is unchanged, `(2^3) div 3` is now the Integer `2`, and a `List<Decimal>` that holds `2^3`
  converts it implicitly. A Decimal power of whole numbers with an exponent of zero or more is computed exactly:
  `2^N` with `N` of `62` is `4611686018427387904`, where it was `4611686018427390000`.

  ELM from another translator that declares a power of Integers as Integer, or of Longs as Long, keeps that type.
  Such a power is `null` with the overflow warning when the exponent turns out negative at run time and the result
  is not a whole number; where the exponent is a negative constant it is compiled as a Decimal power and gives the
  fraction. ELM that declares a power of Integers or Longs as Decimal, as earlier versions of this SDK wrote it,
  still compiles to a Decimal power.

  `ICqlOperators.Power(int?, int?)` now returns `int?` and `Power(long?, long?)` returns `long?`. This is part of the
  change to `GeneratorToolVersion` 7.0.0.0, for which every library is generated again
  ([#2421](https://github.com/FirelyTeam/firely-cql-sdk/pull/2421)); it has no version change of its own. None of the
  checked-in libraries changes. Because CQL evaluation results change, this forces at least a MESO version bump
  ([docs/versioning.md](../../versioning.md))
  ([#1757](https://github.com/FirelyTeam/firely-cql-sdk/issues/1757),
  [#2420](https://github.com/FirelyTeam/firely-cql-sdk/pull/2420)).
