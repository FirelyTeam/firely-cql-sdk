# 1. Translator census

[`TranslatorCensusTest`](../../%28tests%29/TranslatorCensusTest.cs) translates every CQL corpus in the repository with the .NET CQL-to-ELM translator and compares the outcome per library with the baseline files in this directory.

## 1.1. What the test measures

The CQL files of a corpus are the `.cql` files in its directory and its subdirectories, found the same way on Windows and Linux: the extension in any case, hidden files included, and a directory that cannot be read failing the test. A symbolic link to a directory is the exception: Linux follows it and Windows does not, so a corpus should not contain one. They are taken in the order of their path relative to the corpus directory, written with `/`, so when two files declare the same library, the same one is translated and the other reported as the duplicate on Windows and Linux. The reference ELM files (see [1.5.2.](#152-structural-comparison-with-the-reference-elm-a-gate-per-definition)) are found the same way.

Each library in a corpus is resolved through the toolkit's library provider and built on its own, so an exception in one library cannot hide the result of another. Every CQL file ends up in exactly one of three outcomes:

- **clean**: the ELM carries no annotation with error severity (warnings and infos are ignored);
- **errors**: the ELM carries one or more error-severity annotations;
- **crash**: translation threw an exception, or the file could not be loaded at all: its library declaration cannot be parsed, or it declares the same library identifier as another file. A file that cannot be loaded is reported under its path relative to the corpus directory instead of a library identifier.

The test fails when the number of outcomes differs from the number of CQL files, so no file can drop out of the census unnoticed.

The test has one row per corpus run:

| Run | Directory | Additional models | Reference ELM (see [1.5.](#15-elm-checks)) |
|---|---|---|---|
| `demo` | `Cql/CoreTests/Input/LibrarySets/Demo/Cql` | none | `Cql/CoreTests/Input/LibrarySets/Demo/Elm` |
| `coretests-hl7` | `Cql/CoreTests/Input/ELM/HL7` | none | the same directory |
| `authoring` | `Cql/CqlToElmTests/Input/Census/authoring` | none | none |
| `authoring-qicore-4.1.1` | `Cql/CqlToElmTests/Input/Census/authoring` | QICore 4.1.1, US Core 3.1.1 | none |
| `dqm-qicore-2025` | `Cql/CoreTests/Input/LibrarySets/dqm-content-qicore-2025/Cql` | none | none: the reference was produced with QICore |
| `dqm-qicore-2025-qicore-6.0.0` | `Cql/CoreTests/Input/LibrarySets/dqm-content-qicore-2025/Cql` | QICore 6.0.0, US Core 6.1.0 | `Cql/CoreTests/Input/LibrarySets/dqm-content-qicore-2025/Elm` |
| `hedis` | `submodules/firely-cql-sdk-test-corpus/HEDIS/Cql` | none | `submodules/firely-cql-sdk-test-corpus/HEDIS/Elm` |

Every run uses the toolkit's default models (System and FHIR 4.0.1). The QICore runs add the QICore and US Core model infos bundled in `Hl7.Cql.Model`, selected through `CqlToolkitConfig.Models` (see [`Cql/Cql.Model/README.md`](../../../Cql.Model/README.md)). The QICore corpora run both without and with them, so the effect of the model infos stays visible.

## 1.2. Baseline files

### 1.2.1. Known-pass files

`<run>.known-pass.txt` lists the libraries of that run that translate cleanly, one identifier per line in the form `Name-Version`, sorted. Blank lines and lines starting with `#` are ignored.

- A listed library that no longer translates cleanly, or is no longer in the corpus, **fails** the test.
- A library that translates cleanly but is not listed is reported as a `WARNING` in the test output. It does not fail the test; promote it by refreshing the file (see [1.4.](#14-refreshing-the-baselines)) so that it is protected from then on.

### 1.2.2. The HEDIS baselines

The HEDIS corpus is licensed content in the private submodule `submodules/firely-cql-sdk-test-corpus`, so its run is confidential: nothing that identifies its libraries or definitions is committed to this repository or leaves the machine that ran the test. Its baselines, `hedis.known-pass.txt`, `hedis.known-compile.txt` and `hedis.known-parity.txt`, have the same format and rules as the other runs' but live next to the corpus, in `submodules/firely-cql-sdk-test-corpus/HEDIS/Census`. Its warnings and failure messages give counts only and point to the reports, which are written but not attached (see [1.3.](#13-the-report)). When the submodule is not checked out, this row is inconclusive rather than failing.

A refresh of the HEDIS baselines is a commit in the corpus repository, and a submodule pointer bump in this one.

In CI, the HEDIS row runs in the HEDIS job (`TestHedisNet10` in [`build/build-test-sign.yml`](../../../../build/build-test-sign.yml)), which checks out the submodules and runs the census on .NET 10. The other test jobs check out no submodules, so the row is inconclusive there.

### 1.2.3. Compile baseline files

The compile stage (see [1.6.](#16-compiling)) has a baseline of its own, with the same rules. `<run>.known-compile.txt` lists the clean libraries whose ELM compiles to an assembly: a listed library that no longer compiles, or no longer translates cleanly, fails the test, and a compiling library that is not listed is a `WARNING`. For HEDIS it lives in the corpus repository (see [1.2.2.](#122-the-hedis-baselines)).

### 1.2.4. Known-parity files

The structural comparison with the reference ELM (see [1.5.2.](#152-structural-comparison-with-the-reference-elm-a-gate-per-definition)) has a baseline per definition rather than per library, so that one definition that differs does not take the rest of its library out of the check. `<run>.known-parity.txt` lists the definitions whose ELM matches the reference ELM, one per line as `<library>|<definition>`:

```text
CMS122FHIRDiabetesAssessGT9Pct-1.0.000|Denominator
QICoreCommon-4.0.000|isActive(Choice<Condition, Condition>)
CMS122FHIRDiabetesAssessGT9Pct-1.0.000|parameter:Measurement Period
```

A statement is named as the reference ELM names it: a function with its operand types, without their models, so that the name stays the same when this translator's types change. A definition outside the statements is named after its section: `using:`, `include:`, `parameter:`, `codesystem:`, `valueset:`, `code:`, `concept:` or `context:`, then its name. `<library>|(library)` stands for the attributes of the library itself, such as its identifier.

- A listed statement that no longer matches, or is no longer compared because its library no longer translates cleanly, **fails** the test.
- A matching statement that is not listed **fails** the test too, so that the file stays exact: copy the candidate known-parity file over it (see [1.4.](#14-refreshing-the-baselines)). Lines are read as they are, apart from the line ending, since a definition name may begin or end with white space; blank lines and lines starting with `#` are ignored.

Every run with reference ELM has a known-parity file; the HEDIS run's lives in the corpus repository (see [1.2.2.](#122-the-hedis-baselines)).

## 1.3. The report

Every run writes its files into a `TranslatorCensus` folder in the test results directory (the `--results-directory` of `dotnet test`, by default `Cql/CqlToElmTests/TestResults`) and attaches them to the test result, so a TRX logger, and with it CI, keeps them with the test results. The exceptions are the reports and candidate baselines of the HEDIS run, which name libraries and definitions of licensed content: they are written but not attached, and stay on the machine that ran the test.

- `<run>.report.txt`: the summary counts, a histogram of error messages and a line per library with its outcome and messages. The histogram groups messages after replacing quoted strings by `'…'` or `"…"` and digit runs by `N`, and is sorted by the number of libraries affected, so the dominant root cause is at the top. Crashes appear as `Crash: <exception type>: <message>` followed by the first stack frame inside the translator.
- the candidate baseline, named exactly like the committed file it would replace.
- `<run>.elm-report.txt`: the results of the ELM checks (see [1.5.](#15-elm-checks)), including how many function calls in clean libraries the signature check checked and skipped, and how many nodes each known difference rewrote, per library and in all. For the HEDIS run, `hedis.elm-counts.txt` with only the counts is attached instead. A run with a known-parity file also writes its candidate known-parity file.
- `<run>.compile-report.txt`: the compile outcome counts, a histogram of the compile failures, normalized like the message histogram, and a line per clean library with its compile outcome (see [1.6.](#16-compiling)). The candidate compile baseline is written next to it.

The path of each file is printed in the test output.

## 1.4. Refreshing the baselines

After a translator change, run only the census:

```shell
dotnet test Cql/CqlToElmTests/CqlToElmTests.csproj --filter FullyQualifiedName~TranslatorCensus
```

Then copy each candidate baseline from the `TranslatorCensus` folder over the committed file in this directory (for HEDIS, in the corpus repository), and review the diff: removed lines are regressions that need a reason, added lines are libraries that now translate cleanly or compile, or statements that now match their reference ELM. Never edit the files by hand.

## 1.5. ELM checks

Every run also checks the ELM the translator emits, in two ways.

### 1.5.1. Independent checkers (a gate)

The ELM of every library that does not crash is written as JSON and checked by four checkers that do not depend on how it was produced:

- **Read-back.** The `Hl7.Cql.Elm` reader reads the JSON, and writing what it read gives the same JSON. An absent collection and an empty one count as the same, since the reader materializes the empty definition lists the writer leaves out.
- **Schema.** The library as read is written as ELM XML and validated against the ELM schema in [`Cql/Elm/Schema`](../../../Elm/Schema). The library as read is checked, not the translator's own object graph, because what matters is what a consumer of the JSON gets.
- **Signatures.** The signature of every function call that has one, in a statement or a parameter default, must name exactly one definition of the function it calls, in the same library or in an included library of the same corpus ([`ElmSignatureCheck`](../../ElmComparison/ElmSignatureCheck.cs)). The ELM-to-C# compiler converts each argument to the type the signature gives, so a signature naming another overload changes what the generated code calls. This needs no reference ELM. A call without a signature is not checked: this translator writes none on the model conversions it inserts itself, such as calls to the overloaded `FHIRHelpers.ToString`, so those are not covered. Neither is a call into a library that is not in the corpus, or that crashed. The ELM report gives the number of calls in clean libraries that were checked, and of those skipped for either reason, so that a drop in coverage shows; and the structural comparison (see [1.5.2.](#152-structural-comparison-with-the-reference-elm-a-gate-per-definition)) reports a call without a signature where the reference writes one.
- **Includes.** Every node that names a library (its `libraryName`), such as a `FunctionRef`, an `ExpressionRef` or a `CodeSystemRef`, names the local identifier of one of the library's includes ([`ElmOutputCheckers`](../../ElmComparison/ElmOutputCheckers.cs)). A reference to a library that is not included cannot be resolved by a consumer of the ELM. This needs neither the reference ELM nor the other libraries of the corpus.

A clean library that fails any of these checks, or whose ELM cannot be normalized for the comparison, **fails** the test. A library with translation errors carries placeholders where translation failed, so its findings are listed in the report but do not fail the test.

In the confidential HEDIS run such a failure says only how many libraries failed, so its detail, which library and which call, is readable only in the report on a machine that has the private submodule.

### 1.5.2. Structural comparison with the reference ELM (a gate per definition)

When the run has reference ELM (see the table in [1.1.](#11-what-the-test-measures)), the ELM of every clean library is compared with the reference ELM of the same library, found by the identifier the reference declares. Every definition listed in the run's known-parity file (see [1.2.4.](#124-known-parity-files)) must match; the other differences are reported, to show where the two translators disagree and how that changes from one change to the next.

Both sides are first normalized ([`ElmNormalizer`](../../ElmComparison/ElmNormalizer.cs)), which removes differences in spelling only: source locators, local identifiers and annotations are dropped; a type named by a qualified name becomes the equivalent type specifier; absent and empty collections, and absent attributes and their schema defaults (including the ones that differ per node, such as `distinct` on a return clause and on an aggregate clause), count as the same; the members of a choice type and of a tuple type, and the definitions of the library, are sorted. Operands keep their order.

Then the known differences are rewritten on both sides ([`KnownDifferences`](../../ElmComparison/KnownDifferences.cs)): shapes that differ but mean the same, such as a cast that only widens a type. Each is listed, with the test that shows it is harmless, in [the comparison's README](../../ElmComparison/README.md). Any other difference is a real one.

The reference ELM is the ELM checked in for each corpus, produced by the Java translator. For a run with a known-parity file, every reference file must record, in its `CqlToElmInfo` annotation, the translator version the run expects (in `TranslatorCensusTest`) and the options `EnableLocators,EnableResultTypes` with signature level `All`. A file produced otherwise fails the test, because the known-parity file describes the reference as it was: regenerating the reference ELM is a change to the oracle, made on purpose together with the known-parity file.

Every `.json` file in the reference directory and its subdirectories, hidden files included and the extension in any case, must be ELM that declares a library identifier, and no two files may declare the same library. A file that cannot be read or declares no identifier, or a library that more than one file declares, fails the test, and none of those files is compared: picking one of two files would depend on the order of their paths, which differs between Windows and Linux. The failure names the files by their path in the reference directory; for HEDIS it gives only their number, and the ELM report on the machine that ran the test names them.

The comparison ([`ElmStructuralDiff`](../../ElmComparison/ElmStructuralDiff.cs)) matches definitions by name (usings and includes by their local identifier), functions by name and operand types, and everything else by position. A function left over is matched with the one function of the same name and number of operands left on the other side, so that a function whose operand types differ is compared, and fails on its type, rather than being reported as missing on one side and extra on the other. The signature of a function call, which gives the types its arguments are converted to and so which overload is called, is compared where both sides write one, and a call without one where the reference writes one is a `TypeDifference` (`absent vs (<types>)`). A signature that only this translator writes is not compared: the reference writes none on the model conversions it inserts itself, such as `FHIRHelpers.ToConcept`. The reference also writes signatures on operators, which this translator does not; those are not compared. A call that already names another function or library is reported there instead. Every difference is classified:

| Kind | Meaning |
|---|---|
| `ConversionPlacement` | one side converts an expression (`As`, `ToDecimal`, `ConvertsToInteger`, a `FHIRHelpers` conversion, …; see [the comparison's README](../../ElmComparison/README.md#13-conversions)) where the other does not, or converts it differently; the comparison continues with what is converted |
| `MissingNode` | the reference has a node, list or definition this translator does not emit |
| `ExtraNode` | this translator emits a node, list or definition the reference does not have |
| `ReplacedNode` | a different kind of node in the same place; what is below it is not compared, so one difference does not cascade |
| `TypeDifference` | the same node, typed differently: its result type, the type it converts to, tests or declares, the type of a literal, instance or retrieve, or the signature of a function call; a result type present on one side only is not a difference |
| `ValueDifference` | the same node, with a different attribute value, or an attribute present on one side only |

The report gives the totals per kind, a histogram of the differences (grouped by kind, property and detail, the detail normalized like the message histogram in [1.3.](#13-the-report), most widespread first), and per library its differences with their paths. A library whose comparison throws is listed as such and does not stop the run.

## 1.6. Compiling

Every run also compiles the clean libraries to C# and an assembly, the next level after translation: the ELM-to-C#-to-assembly pipeline that runs over the reference ELM in the shipped build runs over the .NET translator's ELM here. The ELM compiled is the JSON as read back by the `Hl7.Cql.Elm` reader, which the ELM checks validated, and it is compiled with the default `ElmToolkitConfig`, which does not allow invalid C#.

A library is compiled together with the libraries it includes, so every clean library ends up in one of four outcomes:

| Outcome | Meaning |
|---|---|
| `compiled` | it compiled to an assembly |
| `blocked` | a library it includes, directly or indirectly, did not translate cleanly, so it was not compiled at all |
| `failed` | it failed to compile itself: in the ELM preprocessor, the code builder, C# generation or the C# compiler; the report gives the innermost exception, and for the C# compiler its first error |
| `cascade` | a library it includes, directly or indirectly, was compiled with it and failed |

`blocked` and `cascade` name the library at the root of the chain of includes: for `blocked` the one that did not translate cleanly, or whose ELM could not be written or read back; for `cascade` the one that failed itself. The baselines are described in [1.2.3.](#123-compile-baseline-files) and the report in [1.3.](#13-the-report).
