## Fixes

- **Code generator** — A null of a value type beside a literal or other non-nullable value no longer evaluates to the
  value type's default, such as 0 for an Integer. `if c then 43 else null` gave 0 when `c` was false or null, and
  `Coalesce(x, null)` gave 0 for a null Integer `x`, when the ELM writes the null as an `As` with a type name over a
  `Null`, as the reference translator does. The generated C# printed that null as a bare `default`, which C# types
  after the operand beside it; in a conditional branch, a switch expression arm and the right side of `??` it now
  prints with its type, such as `default(int?)`. Long, Decimal and Boolean were affected the same way; String,
  Quantity, Date and the other types that are classes in C# were not. This changes CQL evaluation results for those
  expressions, so regenerate the C#. `GeneratorToolVersion` `6.5.0.0` → `6.5.1.0`. (#2082)
