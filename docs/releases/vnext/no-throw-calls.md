## Potentially Breaking

- **CQL to ELM translation** — Some invalid calls that used to translate now report an error, as the Java translator
  does:
  - the name of a function without a call, such as `F` or `A.F`, which gave a `FunctionRef` without arguments, now
    reports "Could not resolve identifier F in the current library." (or "… in library A.");
  - `AgeInYears(1)` and the other `AgeIn…` operators without an `At`, called with an argument, which was dropped;
  - a precision argument in function syntax that is a computed string, which was dropped, or a numeric string such
    as `SameAs(a, b, '3')`, which was read as the precision with that number. Only a string literal naming a
    precision as written in the operator syntax, such as `'Day'`, is accepted.
  - a property of `$this` named like a function, such as `sort by Length`, now resolves to the property instead of a
    call of the function without arguments.

## Fixes

- **CQL to ELM translation** — A function named without a call (`A.F`), a system function called with too few or too
  many arguments in function syntax (`Log(1.0)`, `Ends(x)`, `Flatten()`), and a precision literal that names no
  precision (`SameAs(a, b, 'day')`, `SameAs(a, b, 'foo')`) no longer throw: they report "Could not resolve …" at the call and translation
  goes on. ([#2169](https://github.com/FirelyTeam/firely-cql-sdk/issues/2169))
