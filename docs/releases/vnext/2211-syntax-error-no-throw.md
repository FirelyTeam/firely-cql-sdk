## Potentially Breaking

- **CQL to ELM translation** — CQL with a syntax error no longer makes `CqlToolkit.TranslateToElm()` and
  `CqlToElmConverter.ConvertLibrary` throw `InvalidOperationException`. The library they return holds no definitions
  and reports every syntax error as an error of type `syntax`, positioned at the token or character the parser could
  not read, such as "Syntax error: mismatched input '(' expecting '{'" for `Tuple()`. A host that caught the exception
  to detect a syntax error now finds the errors in the library instead.
  ([#2211](https://github.com/FirelyTeam/firely-cql-sdk/issues/2211))
- **Packager CLI** — A CQL library with a syntax error is no longer reported as "Could not translate CQL to ELM" and
  dropped: like a library with any other translation error, its ELM, holding only the errors, is written and packaging
  goes on. A library that includes it translates with errors for its references into it, instead of being dropped too.
  ([#2211](https://github.com/FirelyTeam/firely-cql-sdk/issues/2211))

## Fixes

- **CQL to ELM translation** — Through `CqlToolkit`, a library without a `library` declaration, an empty one included,
  translates and is named after the identifier it was added under, instead of throwing.
  ([#2211](https://github.com/FirelyTeam/firely-cql-sdk/issues/2211))
