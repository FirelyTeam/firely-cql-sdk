## Fixes

- **CQL to ELM translation** — an unqualified type name that more than one declared model declares, such as
  `AllergyIntolerance` in a library that uses both QICore and US Core, resolves to the first model the library declares
  when that model declares it, as the reference translator does, instead of being reported as ambiguous. A name that the
  first declared model does not declare is still ambiguous among the others. Between System and the models, which one a
  name resolves to is still decided by `AmbiguousTypeBehavior`, which then weighs System against that first declared
  model only.
- **CQL to ELM translation** — an argument that converts implicitly to an alternative of a choice operand is converted
  to that alternative, the first one it converts to, and cast to the choice: a `Date` passed to
  `QICoreCommon.earliest`, whose operand is `Choice<DateTime, Quantity, Interval<DateTime>, Interval<Quantity>>`, is
  converted with `ToDateTime`, and an `Interval<Date>` passed to `QICoreCommon.toInterval` to an `Interval<DateTime>`,
  as the reference translator converts them. Before, such calls failed with `Could not resolve call to operator`. As in
  the reference translator, such a conversion costs a cast more than the conversion alone, so an overload whose operand
  is the alternative itself, or another type the argument converts to implicitly, still takes precedence; and it costs less
  than promoting the argument to a list, so of `F(Choice<Decimal, String>)` and `F(List<Integer>)`, `F(5)` now calls
  the first, where it called the second before. A generic operator such as `=` does not bind its type parameter to a
  choice for such a conversion: `=` between a `Choice<Quantity, DateTime>` and a `Date` still compares `DateTime`
  values.
- **CQL to ELM translation** — overloads that convert the arguments at the same cost are ranked by their operand types,
  as the reference translator ranks them: a simple type, a tuple, a class, an interval, a list, then a choice. A choice
  with both a point and an interval alternative, such as `Condition.onset`, passed to `before` or `in` with a point on
  the other side is now cast to the point instead of being reported as ambiguous. A tie with an argument typed `Any`,
  such as an untyped `null`, is still reported as ambiguous.
