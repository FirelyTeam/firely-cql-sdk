## Fixes

- **Runtime** — `AddMessageLogging` now writes CQL messages at the level of their severity: `Trace`, `Message`,
  `Warning` and `Error` go to Trace, Information, Warning and Error, matched ignoring case. Before, it recognized only
  lowercase names, so every CQL message, and every warning the SDK reports itself, was logged at `LogLevel.None` and
  never written (#2096).
