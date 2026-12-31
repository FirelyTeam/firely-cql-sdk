## Potentially Breaking

- **Runtime, code generation and invocation toolkit** — A duration, a difference or an age is now an uncertainty when
  its Dates, DateTimes or Times do not say enough to give one number, as the specification requires ("the between
  operator does not return a strict integer, it returns an uncertainty", Language Semantics, "Determining Difference
  and Duration"). It used to be one number, counted at the precision the two values share. `days between
  DateTime(2014, 1, 15) and DateTime(2014, 2)`, called `U` below, is the range from 16 to 44. A comparison is `true` or
  `false` when every value in the range gives that answer, and `null` otherwise: `U > 10` is `true` and `U > 20` is
  `null`. Equivalence is never `null`: `~` is `false` for a range of more than one value, even against itself, as in
  `U ~ U`.
  - **What an uncertainty does in an expression.** `+`, `-`, `*`, `div`, negation, `Abs` and `Sum` give the range of
    the results. `Coalesce`, `if`, `case`, lists, tuples and functions keep it. `is null` is `false` and `is Integer`
    is `true`. `mod`, `/`, a conversion to another type (also an implicit one), an index into a list, and
    aggregates such as `Avg` need one value, and are `null`. So `U > 5.5`, `5.5 < U` and `U > 5L` are `null`, although
    every value from 16 to 44 is greater. `Min` and `Max` are `null` when the ranges overlap so that they do not decide
    it. A sort puts ranges that overlap in the order of their lowest and then their highest value. An expression over an
    uncertainty does not signal an error.
  - **Known limitation: tuples, and a list compared with itself.** Two tuples that hold equal ranges, as in
    `Tuple { a: U } = Tuple { a: U }`, and one list that holds a range and is compared with itself, as in
    `{ U + 0 } = { U + 0 }`, still compare as `true`; the result should be `null`
    ([#2422](https://github.com/FirelyTeam/firely-cql-sdk/issues/2422)).
  - **An age at a DateTime is uncertain on the birthday.** `AgeInYearsAt(start of E.period)` with a DateTime converts
    the birth date to a DateTime without a time of day, so on the 18th birthday the age is 17 or 18, and
    `AgeInYearsAt(start of E.period) >= 18` is `null` (it was `true`). It is `true` from the next day. Compare Dates to
    count the whole birthday: `AgeInYearsAt(date from start of E.period) >= 18`. The same holds for months, weeks and
    days, and for every `CalculateAge…At` over a Date and a DateTime. An age in hours, minutes or seconds is always
    uncertain, because no birth date has a time of day.
  - **DateTimes without a time of day are uncertain by a day.** `days between DateTime(2024, 1, 1) and DateTime(2024, 1,
    10)` is 8 or 9 (it was 9), because each can be at any time of its day. Between the Dates `@2024-01-01` and
    `@2024-01-10` it stays 9.
  - **Partial values.** `CalculateAgeInYearsAt(@2009, @2027-03-01)` is 17 or 18 (it was 18), and `months between
    @2012-01 and @2012-03` is 1 or 2 (it was 2).
  - **Milliseconds.** A value that ends at the second has unspecified milliseconds in a count of milliseconds:
    `milliseconds between @2012-03-10T10:20:00 and @2012-03-10T10:20:01.500` is the range from 501 to 1500 (it was
    1500). A count in seconds or a coarser unit between such values stays one number.
  - Results do not change for two Dates that name the day, nor for two DateTimes or Times specified to the second,
    except in the count of milliseconds above.
  ([#2421](https://github.com/FirelyTeam/firely-cql-sdk/pull/2421))
- **CQL to ELM translation** — The ELM for an age at a DateTime changes: `AgeInYearsAt` and the other age functions over
  a DateTime, and `AgeInHours`, `AgeInMinutes` and `AgeInSeconds`, now convert the patient's birth date with `ToDate`
  before `ToDateTime`. The birth date was midnight UTC on that day; it now has no time of day, so the age on the
  birthday is a range, as it is with the ELM of the reference translator. A birth date without a day no longer stops
  the evaluation with an exception. **What to do:** translate the CQL again, to get the age as a range.
  ([#2421](https://github.com/FirelyTeam/firely-cql-sdk/pull/2421))
- **Invocation toolkit** — What a host gets for a definition that can be an uncertainty:
  - `DefinitionInvoker.ReturnType` is `CqlUncertain<int>?` (it was `int?`), whatever the data.
  - `DefinitionInvoker.Invoke` still gives an `int` when the value is known, or `null`. It gives a `CqlUncertain<int>`
    (`Hl7.Cql.Primitives`), with `Low` and `High`, when it stands for more than one value.
  - Within a list or a tuple the values are `CqlUncertain<int>?`, also when they are known. `CertainValue` gives the
    known value, or `null`.

  **What to do:** a host that casts the result of an Integer definition to `int?` has to expect a `CqlUncertain<int>`
  when the definition calculates a duration, a difference or an age.
  ([#2421](https://github.com/FirelyTeam/firely-cql-sdk/pull/2421))
- **Code generator** — `GeneratorToolVersion` is now 7.0.0.0, and the invocation toolkit no longer loads libraries that a
  6.x generator made. **What to do:** regenerate the C# and the assemblies of every library, and repackage FHIR `Library`
  resources that contain them. `InvocationToolkit.IsGeneratorToolVersionSupported` tells whether an assembly has to be
  regenerated. An assembly that a generator up to 6.0.3.0 made names the generator `.NET Code Generation`, which the
  toolkit no longer recognizes: `ReadCqlAssemblyInfo` finds no library in it.
  - A function with an Integer operand also gets a second method in the generated class, with `__Uncertain` at the end
    of its name, which is not a definition of the library.
  - Generating C# fails with an error when a call without a signature can be to more than one function and passes or
    returns an uncertainty.
  ([#2421](https://github.com/FirelyTeam/firely-cql-sdk/pull/2421))
- **Runtime** — `ICqlOperators` changes for uncertainties. **Who sees a difference:** code that implements or calls
  `ICqlOperators` itself.
  - `Age`, `AgeAt`, `CalculateAge`, `CalculateAgeAt`, `DurationBetween` and `DifferenceBetween` return
    `CqlUncertain<int>?` instead of `int?`.
  - `Abs`, `Add`, `In` (an interval), `Modulo`, `Multiply`, `Negate`, `Subtract`, `Sum` and `TruncatedDivide` have a new
    overload over uncertainties. `Equal`, `Equivalent`, `Less`, `LessOrEqual`, `Greater`, `GreaterOrEqual`, `Min` and
    `Max` also take them, without a new overload.
  - `CertainValue` gives the value of an uncertainty that stands for one value, `CertainValues` those of a list of them,
    and `CertainOrNull` a value of any type that has no uncertainty of more than one value in it. `UncertainToAny` and
    `AnyToUncertain` turn an uncertainty into a value of any type and back. `ContainsNull` tells whether a list has a
    null element. None of the new members has a default implementation.
  ([#2421](https://github.com/FirelyTeam/firely-cql-sdk/pull/2421))

## Fixes

- **Code generator** — A type test of a `Coalesce`, such as `Coalesce(A, B) is Integer`, now tests the result of the
  `Coalesce`. The generated C# had no parentheses around `a ?? b`, so it tested only the last argument, or did not
  compile. ([#2421](https://github.com/FirelyTeam/firely-cql-sdk/pull/2421))
