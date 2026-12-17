## Fixes

- **CQL to ELM translation** — an unqualified type name that more than one declared model declares, such as
  `AllergyIntolerance` in a library that uses both QICore and US Core, resolves to the first model the library declares
  when that model declares it, as the reference translator does, instead of being reported as ambiguous. A name that the
  first declared model does not declare is still ambiguous among the others, and a name that System and a model both
  declare is still decided by `AmbiguousTypeBehavior`.
- **CQL to ELM translation** — an argument that converts implicitly to an alternative of a choice operand is converted
  to that alternative, the first one it converts to, as the reference translator does: a `Date` passed to
  `QICoreCommon.earliest`, whose operand is `Choice<DateTime, Quantity, Interval<DateTime>, Interval<Quantity>>`, is
  converted with `ToDateTime`, and an `Interval<Date>` passed to `QICoreCommon.toInterval` to an `Interval<DateTime>`.
  Before, such calls failed with `Could not resolve call to operator`. An overload whose operand is the alternative
  itself still takes precedence.
- **CQL to ELM translation** — overloads that convert the arguments at the same cost are ranked by the types of their
  operands, as the reference translator ranks them: a simple type, a tuple, a class, an interval, a list, then a choice.
  A choice with both a point and an interval alternative, such as `Condition.onset`, passed to `before` or `in` with a
  point on the other side is now cast to the point instead of being reported as ambiguous.
