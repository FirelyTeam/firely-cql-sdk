## Potentially Breaking

- **CQL to ELM translation** — A code system or code that a `valueset`, `code` or `concept` definition names, such as
  `code "C": '1' from A."Typo"`, is now an error when it does not resolve to a code system or code. Such a library
  translated without errors before. A reference into an include that cannot be found reports only the include.
  ([#2170](https://github.com/FirelyTeam/firely-cql-sdk/issues/2170))
- **CQL to ELM translation** — With `LongsRequireSuffix` off, the minimum Integer written with parentheses or leading
  zeros, such as `-(2147483648)` or `-02147483648`, is now an Integer literal, as `-2147483648` already was; it was a
  Long. ([#2170](https://github.com/FirelyTeam/firely-cql-sdk/issues/2170))

## Fixes

- **CQL to ELM translation** — Diagnostics that were lost, repeated or mislabelled
  ([#2170](https://github.com/FirelyTeam/firely-cql-sdk/issues/2170)):
  - a number out of range keeps its own error inside an `Interval` selector, an `in` or `contains`, or a call of an
    overloaded function such as `Coalesce`, that does not resolve, and these add no second error about the untyped
    argument, apart from a wrong number of arguments (an operator such as `+` still does);
  - an Integer or Long out of range is a semantic error rather than a syntax error, the Long message quotes the value,
    and the error of a negative number or quantity covers its sign;
  - the minimum Integer and Long are recognised by their value, so `-02147483648` and `-(9223372036854775808L)` are
    literals rather than errors;
  - an ambiguous `in` or `contains` is reported as ambiguous rather than as a call that does not resolve;
  - a member of a function name, such as `H.x` or `H.x.y`, gets only the error that `H` does not resolve;
  - a `Start` or `End` that does not resolve in `starts within` or a `before`/`after` phrase is reported once, at its
    keyword;
  - a type that a model reached through a used model does not declare, such as `FHIR.nosuchtype` in a library that uses
    only QICore, is reported as a missing type rather than a missing model.
