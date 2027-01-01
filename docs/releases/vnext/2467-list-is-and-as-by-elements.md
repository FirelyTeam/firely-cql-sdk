## Potentially Breaking

- **CQL to ELM translation, code generation and runtime** — `is` against a list type now tests the elements of the
  list, not the type its expression declares, following the rules proposed in
  [FHIR-60605](https://jira.hl7.org/browse/FHIR-60605): a list is of a list type when every element that is not null
  is of the element type, and a list with no elements, or with only null elements, is a `List<Any>` and of no more
  specific list type. So `List<Choice<Integer, String>>{ 1, 2 } is List<Integer>` and
  `List<Any>{ 1, null } is List<Integer>` are now `true` (were `false`), and `List<Integer>{} is List<Integer>` is
  now `false` (was `true`). The translator no longer folds an `is` against a type with a list of anything but `Any`
  in it to a null test, so regenerate ELM and C#
  ([#2467](https://github.com/FirelyTeam/firely-cql-sdk/pull/2467),
  [#2466](https://github.com/FirelyTeam/firely-cql-sdk/issues/2466)).
- **Code generation and runtime** — `as` and `cast` to a list type now give the list where `is` is `true`, and for a
  list with no elements or with only null elements, which can be cast to any list type: `{ null } as List<Integer>`
  and `List<Any>{ 1, 2 } as List<Integer>` are now lists (were `null`). A cast to a list of a choice is unchanged.
  `ICqlOperators` has two new members for this, `AsList<T>(object?)` and `CastAsList<T>(object?)`. A class of your
  own that implements `ICqlOperators` has to add them. Generated C# that calls them needs this runtime.
  `GeneratorToolVersion` is now 7.2.0.0
  ([#2467](https://github.com/FirelyTeam/firely-cql-sdk/pull/2467),
  [#2466](https://github.com/FirelyTeam/firely-cql-sdk/issues/2466)).
