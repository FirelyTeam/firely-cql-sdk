## Potentially Breaking

- **CQL to ELM translation** — a reference from one library to a definition that an included library marks
  `private` is now reported as an error, as the Java translator reports it: "Identifier X in library A is marked
  private and cannot be referenced from another library." This covers expressions, functions (called qualified or
  fluently), parameters, code systems, value sets, codes and concepts, also when the included library is available
  only as ELM. A fluent call still resolves to the first include that has an applicable function, so a private
  function there is reported rather than skipped for a later include. CQL that referenced a private definition of
  another library translated before and now fails. ([#1995](https://github.com/FirelyTeam/firely-cql-sdk/issues/1995))
