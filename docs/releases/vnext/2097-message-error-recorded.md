## Fixes

- **Runtime** — a CQL `Message` whose condition is true and whose severity is `Error` (in any casing, so `'error'`
  counts too) is now recorded on the evaluation's `CqlContext`. The specification has such a message stop the
  evaluation; the SDK hands it to the host without stopping: nothing is thrown, the evaluation runs on and
  definitions return the same values as before. The host reads `CqlContext.HasMessageErrors` once it has read the
  results to the end, and treats them as failed when it is true. `CqlContext.MessageErrors` holds up to
  `CqlContext.MaxRecordedMessageErrors` entries, each a `CqlMessageError` with the code, message and source of the
  call. `UseNewCache` and `DontUseCaching` forget the errors together with the cached results, so read the errors
  before preparing a context for another evaluation; `CqlContext.ClearMessageErrors()` forgets the errors alone.
  Only contexts created by the SDK record errors. Before, such a message only reached `MessageReceived`
  listeners. (#2097)
- **Runtime** — `AddMessageLogging` compares the severity of a `Message` without regard to casing, logs the
  severity `Message` and a missing severity at `Information`, and writes the message text as it is. Before, only
  the lowercase forms `error`, `warning`, `information`, `debug` and `trace` were logged, so the specification's
  `Error`, `Warning`, `Message` and `Trace` were dropped, and a text containing braces was read as a logging
  template, which fails for an unbalanced or positional brace. (#2097)
