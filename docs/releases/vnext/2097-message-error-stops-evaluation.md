## Potentially Breaking

- **Runtime** — a CQL `Message` whose condition is true and whose severity is `Error` now stops the evaluation, as
  the specification has it: a `CqlException<CqlMessageError>` that carries the code, message and source of the
  call is thrown through the definition being invoked. Before, the message only reached `MessageReceived`
  listeners and the evaluation returned a value. The severity is compared without regard to casing, so a library
  that passes `'error'` is stopped too. Listeners are told before the exception is thrown.
  - The libraries most likely to be affected are the shared helpers. `FHIRHelpers.ToQuantity` reports a FHIR
    `Quantity` with a comparator, or with a system other than UCUM, this way. So every expression that converts
    such a quantity implicitly now fails where it gave null or false: a comparison such as
    `Observation.value > 3 'mg'`, and every `ConvertsTo…` function over a choice that holds one, including the
    guard `where ConvertsToQuantity(O.value)`. Common helpers that turn a FHIR `Timing` or a string into an
    interval report those values the same way.
    Two test cases of CMS69 in the CMS 2025 content (dqm-content-qicore-2025) hold a BMI whose system is
    `https://ucum.org` instead of `http://unitsofmeasure.org`: their `Numerator` and the BMI definitions now
    fail, while the other populations evaluate as before.
  - An operand of `and`, `or` or `implies` can be evaluated where the other operand already decides the result,
    and an `Error` message in it stops the evaluation as well.
  - A list result that is computed while it is enumerated, as the result of a `sort` is, throws from the
    enumeration when the message is in its sort key, not from the invocation.
  - New public API: a host that wants the results of an evaluation together with the errors its logic reported
    sets `CqlContext.RecordMessageErrors` before evaluating. Nothing is thrown then, values are as before, and the
    host reads `CqlContext.HasMessageErrors` and `CqlContext.MessageErrors` once it has read the results to the
    end. `MessageErrors` holds up to `CqlContext.MaxRecordedMessageErrors` entries and keeps them until
    `CqlContext.ClearMessageErrors()` is called. Only contexts created by the SDK can record errors.
  ([#2097](https://github.com/FirelyTeam/firely-cql-sdk/pull/2097))

## Fixes

- **Runtime** — `AddMessageLogging` logs a `Message` with a missing severity, or with a severity the specification
  does not name, at `Information` instead of not at all, and writes the message text as it is. Before, a text
  containing braces was read as a logging template, which fails for an unbalanced or positional brace. The source
  of the message is no longer passed to the logger.
  ([#2097](https://github.com/FirelyTeam/firely-cql-sdk/pull/2097))
