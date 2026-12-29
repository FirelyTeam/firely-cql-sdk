## Potentially Breaking

- **Runtime** — Multiplying and dividing quantities (`*`, `/`, `div`) now answers in the units of the operands
  instead of UCUM base units. This changes CQL evaluation results: the amount is the same, but the value and the unit
  it is written in differ.

  | Expression | Result | Result before |
  |---|---|---|
  | `12 'cm' * 3 'cm'` | `36 'cm2'` | `0.0036 'm2'` |
  | `12 'cm2' / 3 'cm'` | `4 'cm'` | `0.04 'm'` |
  | `5 'mg' / 1 'd'` | `5 'mg/d'` | `0.0000000578… 'g.s-1'` |
  | `6 'kg' / 2 's'` | `3 'kg/s'` | `3000 'g.s-1'` |
  | `2 'm' * 3 'cm'` | `600 'cm2'` | `0.06 'm2'` |
  | `2 'kg' / 1 'g'` | `2000 '1'` | `2000 ''` |

  The rule is the one of the FHIRPath specification (quantity multiplication and division), which the CQL Reference
  leaves open beyond its examples. When the complete units of the operands are commensurable (`'m'` and `'cm'`), the
  value in the less granular unit is converted to the most granular one; on equal size the left operand's unit is
  used. Then the units are combined: a unit that occurs in both operands adds its exponents, or subtracts them for a
  division, and other units are kept side by side, so `6 'mg' / 2 'kg.d'` is `3 'mg/kg/d'`. A unit whose exponent
  becomes 0 drops out, and the unit is `'1'` when none remain; it used to be an empty string. Units without a
  dimension, such as `'%'`, `'[IU]'` and `'{cells}'`, are not converted into each other. Units with parentheses, such
  as `'mL/(kg.h)'`, and units with a whole number as a factor, such as `'10.L/min'` or `'mg/(8.h)'`, used to give
  `null` and are now read. The result is written without parentheses: `2 'mL/(kg.h)' * 3 'h'` is `6 'mL/kg'`. A
  number factor stays in the unit like any other part of it, so `2 '10.L/min' * 3 'min'` is `6 '10.L'`, and it counts
  towards the size of a unit, so `2 '10.L/min' * 3 'L/min'` is `60 'L2/min2'`.

  Code that compares the unit string of such a result, or reads its value as an amount in base units, has to change.
  Comparing the result with another quantity is not affected by the unit it is written in. Because CQL evaluation
  results change, this forces at least a MESO version bump ([versioning](../../versioning.md)).
  ([#2357](https://github.com/FirelyTeam/firely-cql-sdk/pull/2357),
  [#2271](https://github.com/FirelyTeam/firely-cql-sdk/issues/2271))
