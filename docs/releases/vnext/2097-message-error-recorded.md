## Fixes

- **Runtime** — a CQL `Message` whose condition is true and whose severity is `Error` (in any casing, so `'error'`
  counts too) is now recorded on the evaluation's `CqlContext`. The specification has such a message stop the
  evaluation; the SDK hands it to the host without stopping: nothing is thrown, the evaluation runs on and
  definitions return the same values as before. The host reads `CqlContext.HasMessageErrors` once it has read the
  results to the end, and treats them as failed when it is true. `CqlContext.MessageErrors` holds up to
  `CqlContext.MaxRecordedMessageErrors` entries, each a `CqlMessageError` with the code, message and source of the
  call. The errors stay until `CqlContext.ClearMessageErrors()` is called; a context that is used for another
  evaluation is reset with that method together with `UseNewCache`.
  Only contexts created by the SDK record errors. Before, such a message only reached `MessageReceived`
  listeners. (#2097)
- **Runtime** — `AddMessageLogging` compares the severity of a `Message` without regard to casing, logs `Message`,
  a missing severity and any severity the specification does not name at `Information`, and writes the message text
  as it is. Before, only the lowercase forms `error`, `warning`, `information`, `debug` and `trace` were logged, so
  the specification's `Error`, `Warning`, `Message` and `Trace` were dropped, and a text containing braces was read
  as a logging template, which fails for an unbalanced or positional brace. The source of the message is no longer
  passed to the logger. (#2097)
