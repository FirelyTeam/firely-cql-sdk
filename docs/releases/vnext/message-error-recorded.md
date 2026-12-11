## Fixes

- **Runtime** — a CQL `Message` whose condition is true and whose severity is `Error` (in any casing, so `'error'`
  counts too) is now recorded on the evaluation's `CqlContext`. It is not thrown and the evaluation runs on, so
  definitions return the same values as before; the host reads `CqlContext.HasMessageErrors` and
  `CqlContext.MessageErrors` after invoking definitions and decides what to do with the results. Each entry is a
  `CqlMessageError` with the code, message and source of the call. A context that is reused for another evaluation
  is reset with `CqlContext.ClearMessageErrors()`. Before, such a message only reached `MessageReceived` listeners.
  (#2070)
- **Runtime** — `AddMessageLogging` compares the severity of a `Message` without regard to casing and logs the
  severity `Message` at `Information`. Before, only the lowercase forms `error`, `warning`, `information`, `debug`
  and `trace` were logged, so the specification's `Error`, `Warning`, `Message` and `Trace` were dropped. (#2070)
