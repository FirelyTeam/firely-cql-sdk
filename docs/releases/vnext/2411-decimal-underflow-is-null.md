## Potentially Breaking

- **Runtime** — a Decimal multiplication, division, `Power`, `Exp`, `Ln` or `Log` whose result is not zero but closer
  to zero than the Decimal step size of 10^-8 now gives `null`, with the overflow warning in the evaluation log. It
  returned the small value, which compares as equal to 0 because comparison uses 8 digits after the decimal point;
  "operations that cause arithmetic overflow or underflow, or otherwise cannot be performed (such as division by 0)
  will result in null" (CQL 1.5.3, Appendix B - CQL Reference, Arithmetic Operators). This changes CQL evaluation
  results:
  - `0.0001 * 0.00001`, `1.0 / 1000000000.0` and `Power(0.001, 3.0)` are `null` (each was `0.000000001`).
  - `Log(1.00000001, 10.0)` is `null` (it was about `0.0000000043`).
  - `0.00001 * 0.0001 * 1000000.0` is `null` (it was `1.0`), because the first product underflows.

  A result of 10^-8 or more in magnitude, a zero result of a zero operand, and an operand that already has more than 8
  digits after the decimal point are unchanged: `0.000000001 * 100000000` is `0.1`. The same holds for quantities
  where their values are multiplied or divided directly: a quantity multiplied or divided by a quantity of unit `'1'`,
  and two quantities of the same unit divided. Addition, subtraction, the aggregate functions and the multiplication
  and division of quantities that need a unit conversion are unchanged. Because CQL evaluation results change, this
  forces at least a MESO version bump ([versioning](../../versioning.md)).
  ([#2411](https://github.com/FirelyTeam/firely-cql-sdk/pull/2411),
  [#2410](https://github.com/FirelyTeam/firely-cql-sdk/issues/2410))
