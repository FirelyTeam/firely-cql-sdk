## Potentially Breaking

- **CQL to ELM translation** — Some invalid calls that used to translate now report an error, as the Java translator
  does:
  - the name of a function without a call, such as `F` or `A.F`, which gave a `FunctionRef` without arguments, now
    reports "Could not resolve identifier F in the current library." (or "… in library A.");
  - `AgeInYears(1)` and the other `AgeIn…` operators without an `At`, called with an argument, which was dropped;
  - a precision argument in function syntax that is not a string literal naming a precision (such as
    `Overlaps(a, b, 'day')`, or a computed string), which was dropped.

## Fixes

- **CQL to ELM translation** — A function named without a call (`A.F`), a system function called with too few or too
  many arguments in function syntax (`Log(1.0)`, `Ends(x)`, `Flatten()`), and a precision argument that names no
  precision (`SameAs(a, b, 'foo')`) no longer throw: they report "Could not resolve …" at the call and translation
  goes on. ([#2169](https://github.com/FirelyTeam/firely-cql-sdk/issues/2169))
