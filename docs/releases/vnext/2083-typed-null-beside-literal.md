## Fixes

- **Code generator** — A null of a value type beside a literal or other non-nullable value no longer evaluates to the
  value type's default, such as 0 for an Integer. `if c then 43 else null` gave 0 when `c` was false or null, and
  `Coalesce(x, null)` gave 0 for a null Integer `x`. The generated C# printed such a null as a bare `default`, which
  C# types after the operand beside it; in a conditional branch, a switch expression arm and the right side of `??`
  it now prints with its type, such as `default(int?)`. Which nulls printed that way depends on the ELM: one written
  as an `As` with a type name over a `Null`, as the reference translator writes it, a `Null` that carries the type
  itself, and the null an operator such as `Width` reduces to for a null argument. Integer, Long, Decimal and Boolean
  were affected, and a tuple on the right side of `Coalesce`; String, Quantity, Date and the other types that are
  classes in the generated C# were not, and neither was a `null` literal in ELM written by this SDK's translator,
  which prints as `null as int?`. This changes CQL evaluation results for the affected expressions, so regenerate
  the C#. `GeneratorToolVersion` `6.6.0.0` → `6.6.1.0`. (#2082) (#2083)
