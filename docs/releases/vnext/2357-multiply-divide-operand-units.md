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

  The unit of each operand is read as a product of terms. A term of the right operand with the same unit as a term of
  the left operand adds its exponent, or subtracts it for a division. A term with another unit of the same dimension
  (`'m'` and `'cm'`, `'mg'` and `'kg'`) is first converted to the most granular of the two. A term whose exponent
  becomes 0 drops out, and the unit is `'1'` when none remain; it used to be an empty string. Units without a
  dimension, such as `'%'`, `'[IU]'` and `'{cells}'`, combine only with the same unit. A unit with parentheses, such as
  `'mL/(kg.h)'`, used to give `null` and is now read. A unit with a number as a factor, such as `'10.L/min'`, is not
  read term by term and behaves as before.

  Code that compares the unit string of such a result, or reads its value as an amount in base units, has to change.
  Comparing the result with another quantity is not affected by the unit it is written in. Because CQL evaluation
  results change, this forces at least a MESO version bump ([versioning](../../versioning.md)).
  ([#2357](https://github.com/FirelyTeam/firely-cql-sdk/pull/2357),
  [#2271](https://github.com/FirelyTeam/firely-cql-sdk/issues/2271))
