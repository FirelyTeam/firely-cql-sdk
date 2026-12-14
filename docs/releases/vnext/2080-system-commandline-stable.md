## Dependency Updates

- **Packager CLI** — `SystemCommandLineVersion`: `2.0.0-beta4.22272.1` → `3.0.1`, the first stable `System.CommandLine`
  the Packager CLI uses. `System.CommandLine.NamingConventionBinder`, which never left preview, is no longer used. The
  commands, options, exit codes and configuration binding are unchanged. In `--help`, `--help` and `--version` are now
  listed before the global options instead of after them (#2080).
