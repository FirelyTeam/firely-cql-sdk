## Potentially Breaking

- **Runtime** — a CQL `Message` whose condition is true and whose severity is `Error` now stops the evaluation, as
  the specification has it: the definition being invoked throws a `CqlException<CqlMessageError>` that carries the
  code, message and source of the call. Before, the message only reached `MessageReceived` listeners and the
  evaluation returned a value. The severity is compared without regard to casing, so a library that passes
  `'error'` is stopped too. Listeners are told before the exception is thrown. An operand of `and`, `or` or
  `implies` can be evaluated where the other operand already decides the result, and an `Error` message in it
  stops the evaluation as well. (#2097)

## Features

- **Runtime** — a host that wants the results of an evaluation together with the errors its logic reported sets
  `CqlContext.RecordMessageErrors` before evaluating. An `Error` message is then not thrown: the evaluation runs
  on, and the host reads `CqlContext.HasMessageErrors` and `CqlContext.MessageErrors` once it has read the results
  to the end. `MessageErrors` holds up to `CqlContext.MaxRecordedMessageErrors` entries and keeps them until
  `CqlContext.ClearMessageErrors()` is called. Only contexts created by the SDK can record errors. (#2097)

## Fixes

- **Runtime** — `AddMessageLogging` logs a `Message` with a missing severity, or with a severity the specification
  does not name, at `Information` instead of not at all, and writes the message text as it is. Before, a text
  containing braces was read as a logging template, which fails for an unbalanced or positional brace. The source
  of the message is no longer passed to the logger. (#2097)
