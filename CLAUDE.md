# Firely CQL SDK

This project also maintains GitHub Copilot instructions under [.github/copilot-instructions.md](.github/copilot-instructions.md) and `.github/copilot-instructions/`. This file is the Claude Code equivalent — ported from those documents, with task-specific workflows moved to skills (see the bottom of this file) so they load only when needed.

If the user gives a memory-style instruction ("remember...", "never...", "always..."), add it to this file immediately (or the relevant skill, if it's specific to one workflow) rather than only remembering it for the session.

**Keep this in sync with the Copilot instructions.** When you add, remove, or change a rule here (or in a `.claude/skills/` file), check whether `.github/copilot-instructions.md` or one of its sub-documents states the same rule and needs the equivalent update, and vice versa. A universal convention or gotcha shouldn't exist in one file and not the other; a task-specific workflow should have exactly one canonical copy (here, in `.claude/skills/`), with the Copilot side linking to it rather than restating it.

## Repository map

Read this before searching. Build `Cql-Sdk.slnf`; SDK and test projects target `net10.0` (set in `cql-sdk.props`).

**Pipeline, in order, under `Cql/`** (assembly names in parentheses where they differ from the folder):

| Project | Role | Start at |
|---|---|---|
| `Cql.Grammar` (`Hl7.Cql.CqlToElm.Grammar`) | ANTLR grammar `cql.g4` and its generated parser | `cqlParser.cs` |
| `Cql.CqlToElm` | CQL text to ELM: visitors, overload resolution, system library, translation messages | `Visitors/ExpressionVisitor.cs`, `InvocationBuilder.cs`, `Builtin/SystemLibrary.cs`, `MessageProvider.cs` |
| `Elm` | ELM object model (generated from the XSD) and its JSON/XML serialization | `Elm.g.cs`, `Library.cs` |
| `Cql.Model` | Model info (FHIR and System types) | `Models/`, `Models.cs` |
| `Cql.Compiler` | ELM to a typed intermediate representation; binds each ELM node to an `ICqlOperators` method | `CodeBuilder.cs`, `CqlOperatorsBinder.*.cs`, `CodeModel/`, `Preprocessing/` |
| `CodeGeneration.NET` | Prints the IR as C# and compiles it; holds `GeneratorToolVersion` | `LibrarySetCSharpCodeGenerator.*.cs`, `CSharpEmitter.*.cs`, `AssemblyCompiler.cs`, `_CODE GENERATOR VERSION_.cs` |
| `Cql.Invocation` | Loads generated assemblies and invokes definitions; one `LibraryInvoker.<major>.<minor>.cs` per supported generator version | `Toolkit/InvocationToolkit.cs`, `Toolkit/LibrarySetInvoker.cs`, `Toolkit/Internal/` |
| `Cql.Runtime` | Everything generated code calls at run time: `ICqlOperators` and its `CqlOperators` implementation, `CqlContext`, comparers, type and unit conversion, value sets | `Operators/`, `Runtime/CqlContext.cs`, `Comparers/`, `Conversion/`, `ValueSets/` |
| `Cql.Abstractions` (`HL7.Cql.Abstractions`) | CQL primitive types, `CqlException<TError>` and the `ICqlError` structs, `ReflectionUtility`, definition attributes | `Primitives/`, `Exceptions/`, `Abstractions/Infrastructure/` (see [its CLAUDE.md](Cql/Cql.Abstractions/CLAUDE.md)) |
| `Iso8601` | `DateIso8601`, `DateTimeIso8601`, `TimeIso8601` and `DateTimePrecision`, the values inside `CqlDate`, `CqlDateTime` and `CqlTime` | the three `*Iso8601.cs` files |
| `Cql.Firely` (`Hl7.Cql.Fhir`) | FHIR bindings on the Firely .NET SDK: `FhirCqlContext`, `FhirTypeConverter`, `FhirTypeResolver`, `BundleDataSource` | the files of those names |
| `Cql.Packaging`, `PackagerCLI` (`Hl7.Cql.Packager`) | Packaging CQL/ELM/assemblies into FHIR `Library` resources; the `dotnet` tool that drives it | `ResourcePackager.cs`; `PackagerCLI/Commands.*` |
| `Cql` (`Hl7.Cql`) | Meta-package, no code | |

**Where an operator lives.** `ICqlOperators` is one interface in `Cql/Cql.Runtime/Operators/ICqlOperators.cs`; its implementation is split over `CqlOperators.<Family>.cs` in that folder: `ArithmeticOperators`, `AggregateFunctions`, `ComparisonOperators`, `DateTimeOperators`, `EqualityAndEquivalence`, `IntervalOperators` plus `IntervalBoundaries`, `ListOperators`, `LogicalOperators`, `NullologicalOperators`, `StringOperators`, `TypeOperators` (conversions, `ConvertQuantity`), `ClinicalOperators2` (age, codes, value sets), `FusedOperators` and `CrossJoin` (query fusion). Date, time and quantity arithmetic itself is on the primitives (`CqlDate.Add`, `CqlQuantity`, in `Cql.Abstractions/Primitives/`); unit conversion is `UnitConverter` and `UcumConversionExtensions` in `Cql.Runtime/Conversion/`; overload resolution at translation time is `InvocationBuilder` in `Cql.CqlToElm`.

**Tests.** `Cql-Sdk.slnf` builds two test projects, both MSTest, under `Cql/`; other suites live beside what they test (`tools/XsdToCSharpConverterTests`).

- `CoreTests`: unit tests for runtime, compiler, primitives and FHIR binding, one file per concern (`CqlDateTests.cs`, `AggregateOperatorTests.cs`, …). `CSharp/*.g.cs` are golden files checked by `CSharpGenerationGoldenTests`; `Input/ELM/` holds the ELM they are generated from.
- `CqlToElmTests`: translator tests, one `(tests)/<Operator>Test.cs` per operator. `(tests)/XmlTest.cs` is the CQL conformance suite: it translates, evaluates and checks every case in `Input/DQIC/*.xml`. Those files are unmodified copies of cqframework/cql-tests and are never edited, except `CqlAgeTest.xml` and `FirelyAdditionsTest.xml`, which are Firely's own and where SDK-only cases go (see [their README](Cql/CqlToElmTests/Input/DQIC/README.md)). A case that does not hold for this SDK is listed with its reason in `(tests)/SkippedTests.cs` (`DoesNotCompile`, `DoesNotMatchExpectation`).
- The HEDIS census baselines (`HEDIS/Census/hedis.known-pass.txt`, `HEDIS/Census/hedis.known-compile.txt`, and `HEDIS/Census/hedis.known-parity.txt`) live in the `submodules/firely-cql-sdk-test-corpus` submodule, not in `Cql/CqlToElmTests/Input/Census/`. When a translator change moves the HEDIS census, commit the refreshed baselines in [FirelyTeam/firely-cql-sdk-test-corpus](https://github.com/FirelyTeam/firely-cql-sdk-test-corpus) and bump the submodule pointer in the same SDK PR. See the [corpus README](https://github.com/FirelyTeam/firely-cql-sdk-test-corpus#readme) for how to refresh the corpus itself.
- The HEDIS corpus is NCQA-licensed and confidential: never put a HEDIS library or definition name in this public repository, its PRs, issues, or CI logs. The census attaches no HEDIS report and gives counts only.
- `Benchmarks`: BenchmarkDotNet micro-benchmarks.

**Elsewhere:** `tools/CqlTooling/` holds the measure pipeline's MSBuild tooling (CQL to ELM to C# to FHIR), which `CoreTests` uses to regenerate its ELM; `Demo/` holds the project that runs it over `dqm-content-qicore-2025`, described in [docs/demo-projects.md](docs/demo-projects.md); the demo projects themselves live in [FirelyTeam/firely-cql-sdk-demos](https://github.com/FirelyTeam/firely-cql-sdk-demos), on the SDK's NuGet packages; `submodules/Firely.Cql.Sdk.Integration.Runner` is the private MADiE integration suite; `submodules/firely-cql-sdk-test-corpus` is the private test corpus: the HEDIS CQL and Java ELM, the HEDIS census baselines and the `Hedis.GoldenTests` project that CI runs; `spec/` is the CQL and FHIR spec mirror (below); `tools/` also holds the spec condenser, the XSD-to-C# converter and the Mermaid renderer; `build/` holds the Azure pipeline; `Examples/` holds the public samples (`CqlSdkExamples`, stable API), with the CQL and ELM they read under its own `input/` folders; `docs/` holds the design documents, starting with [docs/cql-engine-architecture.md](docs/cql-engine-architecture.md).

## Working style

- When asked for ideas, suggestions, or "what's the best way to..." — discuss 2-3 options with trade-offs and wait for the user to pick one before implementing. Don't jump straight to code for exploratory questions.
- When running PowerShell via a terminal tool, always use non-interactive mode (`-NonInteractive`) — interactive PowerShell/`dotnet repl` sessions will hang waiting for input. Don't open an interactive shell unless explicitly asked.
- Prefer the GitHub CLI (`gh`) over raw HTTP/browser steps for issue/PR lookup and edits. If it's missing, install and authenticate it first.
- Tick off acceptance-criteria checkboxes in a PR's linked issue (and the PR body) automatically, whenever their truth may have changed: after pushing work, after a follow-up commit that addresses review comments, and when reviewing a PR — including someone else's. Do it before reporting the review or the task done — see the `sync-acceptance-criteria` skill.
- After fixing a review comment and pushing the fix, mark that conversation resolved (it doesn't happen automatically) — see the `resolve-pr-review-comments` skill.
- While reviewing someone else's PR, never commit to that PR branch. Send findings to the author (or `@copilot`) to apply instead; if a reviewer pushes code, that reviewer has now contributed to the branch and the review is no longer eligible as approval, so a second reviewer becomes required. Merging the base branch into the PR without conflicts is the one exception: it adds no code of the reviewer's own, so the reviewer may do it, and their approval still counts. Resolving a conflict is writing code, so a base merge with conflicts goes to the author (or `@copilot`) like any other change.
- When requesting `@copilot` to apply PR changes, post a PR comment (not only a review body mention) that includes the complete ask in that comment: exact file path, concrete before/after change, and rationale. Do not post pointer-only asks like "apply item 11."
- When checking whether `@copilot` work landed, check all channels: issue comments, PR reviews, inline PR comments, and timeline events (`copilot_work_started`/`copilot_work_finished`). If a session finished and head SHA did not change, nothing was applied. Any `since` filter must use the real source event timestamp, not an approximate rounded time.
- When picking up a PR for review, report ahead/behind counts from `git rev-list --left-right --count <branch>...origin/<base>` (first count is ahead, second is behind), and report PR mergeability (`mergeable`, plus `mergeStateStatus` when available), then ask whether to merge the base into it before reviewing — do not decide unilaterally. Reviewing a stale branch means reviewing against a world that has moved, but a base merge re-triggers CI and can surface conflicts mid-review, so the call is the user's. If the branch is 0 behind, say so and carry on. When the user agrees, the reviewer may merge it in, by a merge commit or GitHub's 'Update branch' button, as long as there are no conflicts.
- When a convention change is needed in `CLAUDE.md` or `.github/copilot-instructions/`, file an issue and have `@copilot` apply it on a branch instead of editing instruction files ad hoc in a local working copy.

## Code conventions (non-obvious ones)

- **Copyright headers** (`*.cs`, not `*.g.cs`): For new files, use the standard header shown in [.github/copilot-instructions/04-development-guidelines.md](.github/copilot-instructions/04-development-guidelines.md). **Never modify an existing file's header** — if Firely isn't already listed as a contributor there, leave it as-is.
- **`InternalsVisibleTo`** goes in the `.csproj` (`<InternalsVisibleTo Include="ProjectName" Key="$(LibraryPKHash)" />`), never in `AssemblyInfo.cs`.
- New internal-only utility types/files should stay `internal`, not `public` — only expose what's meant for external consumption.
- A public type that wants value semantics is a `record` or a `readonly record struct` declared without a positional parameter list. It has get-only properties and an `internal` constructor. Keep the constructor `public` only when code outside the SDK's assemblies, such as generated C#, has to create instances, and even then don't make the record positional. Use an `internal init` only where the SDK itself needs a `with` expression. Internal and private types may stay positional. Existing public positional records stay as they are until a release that may break compiled consumers, because changing them is itself a breaking change.
- A new `.cs` file needs its own `#nullable enable` directive after the header only when its project does not enable nullable. Where the project sets `<Nullable>enable</Nullable>`, as `cql-base.props` does for every SDK project, leave it out.
- Check `GlobalUsings.cs` before adding a `using` — don't duplicate what's already global.
- **Reflection goes through [`ReflectionUtility`](Cql/Cql.Abstractions/Abstractions/Infrastructure/ReflectionUtility.cs)**, not string-based lookups. Use `MethodOf(() => x.Method(…))`, `PropertyOf(() => x.Prop)`, `ConstructorOf(() => new T(…))` and `GenericMethodDefinitionOf(() => x.Generic<T>(…))` instead of `typeof(X).GetMethod("Name")` / `GetProperty("Name")`. The expression form is checked by the compiler, follows renames, and returns a non-null result or throws with the offending expression in the message — so it also removes the `!` and the null-guard that string lookups drag along. The class is `internal` to `HL7.Cql.Abstractions`, which grants `InternalsVisibleTo` to every SDK assembly (`Hl7.Cql.Runtime`, `Hl7.Cql.Fhir`, `Hl7.Cql.Compiler`, …) plus `CoreTests`, so it is available essentially everywhere. `nameof` in a `GetMethod`/`GetProperty` call is not a substitute: it survives renames but still resolves by string at run time and still cannot see an overload change.
- **The only place backstory goes is the PR description.** Why a thing was once done, which PR or issue caused it, what used to be pinned, broken or worked around, what a rule is a reaction to — none of it belongs in source, project or config files, **and none of it belongs in instruction or documentation files either**, this one included. State the rule or the constraint as it is *now* ("raise this property rather than pinning one package") and stop; the reader does not need to know what it replaced. Release notes are the one exception, being a record of what each release shipped.
- Naming: `CqlSdk` prefix for example projects, `Hl7.Cql` namespace prefix for core SDK assemblies.
- Project docs (READMEs, `docs/`) use hierarchical heading numbers (`# 1.`, `## 1.1.`, `### 1.1.1.`) and always cross-reference other documents with real Markdown links (`[label](relative/path.md)`), never a bare filename. Internal-only packages should describe what they do in their README but skip usage code samples (only packages meant for direct consumer use get those).
- **Mermaid diagrams** in markdown docs must be pre-rendered to `.svg` and embedded as an image, not left as a raw `` ```mermaid `` fenced block — GitHub's inline renderer doesn't reliably support `classDiagram` `namespace` blocks, multi-target `style` directives, or custom `<<stereotype>>` annotations, which this repo's diagrams use. See the `generate-svg-from-mermaid` skill.

## Nullological operators — interface vs implementation return type

`IsNull`/`IsTrue`/`IsFalse` on [`ICqlOperators`](Cql/Cql.Runtime/Operators/ICqlOperators.cs) **must** return `bool?` even though the CQL spec (§9.B) guarantees they never return null — this keeps the operator-binding system consistent across all operators. The implementation class (`CqlOperators`) returns the narrower `bool`, which implicitly converts. Don't "fix" the interface to `bool`.

## CQL evaluation errors: use `ICqlError` + `CqlException<TError>`, not raw .NET exceptions

For any error the CQL spec says should "signal an error to the calling environment" during expression evaluation (arithmetic failures, type mismatches, spec-mandated date/time errors, etc.), throw a `CqlException<TError>` wrapping a `public readonly record struct` implementing `ICqlEvaluationError` (an `ICqlError`) — not `InvalidOperationException`/`ArgumentException` (those stay reserved for actual programming errors, e.g. bad method arguments).

The struct holds raw metadata (unit name, value, etc.) as get-only properties, set by its constructor; `GetMessage()` builds the human-readable string lazily, on demand, rather than at the throw site. This keeps error handling strongly-typed (`catch (CqlException<CqlUcumYearArithmeticError> e)`) and avoids allocating message strings for errors that get caught without ever being displayed.

```csharp
// correct — metadata in, message built lazily
public readonly record struct CqlArithmeticError : ICqlEvaluationError
{
    internal CqlArithmeticError(string unit, string calendarEquivalent)
    {
        Unit = unit;
        CalendarEquivalent = calendarEquivalent;
    }

    public string Unit { get; }
    public string CalendarEquivalent { get; }

    public string GetMessage() => $"Use '{CalendarEquivalent}' instead of UCUM unit '{Unit}'.";
}
// wrong — don't pass a pre-built message string into the struct
```

Put the struct in the `Errors/` folder of the area that throws it, with namespace `<that area's namespace>.Errors`, as `Cql.Invocation/Toolkit/Errors/` does with `Hl7.Cql.Invocation.Toolkit.Errors`; `Hl7.Cql.Exceptions` keeps only the exception machinery. A host tells an evaluation error from a failure inside the SDK with `catch (CqlException e) when (e.Error is ICqlEvaluationError)`, and `CqlException.EvaluationFrames` names the CQL definitions that were being evaluated, innermost first; `GetCqlEvaluationFrames()` reads the same from any other exception. See [Cql/Cql.Abstractions/CLAUDE.md](Cql/Cql.Abstractions/CLAUDE.md) for how that project is organized.

## FHIR `Library.Name` vs `Library.Id`

These are **not interchangeable**. `Library.Name` is the canonical identifier used for `CqlVersionedLibraryIdentifier` and CQL `library` declarations; `Library.Id` is just the FHIR server resource id. Never fall back with `library.Name ?? library.Id` — validate `Name` is present and fail explicitly if not. Always build identifiers via `CqlVersionedLibraryIdentifier.ParseFromIdentifierAndVersion(name, version)`, not manual string formatting.

## CQL specification conformance

`/spec/cql/condensed/` (see `/spec/cql/README.md` for the section index and which spec version is mirrored) is the authoritative CQL 1.5.3 Release 1 Errata 2 spec for this repo — a markdown mirror kept because `cql.hl7.org` may be unreachable in some environments. Check it before implementing/reviewing/fixing any CQL operator, and when writing tests for operator semantics. If `cql.hl7.org` turns out to be reachable during a session, tell the user — it may mean the local mirror needs updating.

A similar mirror for FHIR spec pages actually used by this repo (e.g. `Measure`/`Library` resource definitions, Quality Measure IG conformance) lives at `/spec/fhir/condensed/`, fetched on demand per-page via `tools/condense_spec/fetch_fhir_page.py <url>` rather than vendored wholesale — see `/spec/fhir/README.md` for which pages are cached and when they were last fetched.

## Validating emitted output

A test that pins the exact text of something the SDK emits answers "did the output change?", never "is the output correct?" — and when the expectation written first is itself wrong, the assertion turns a defect into a defended invariant. So wherever the emitted format has an independent checker, assert against it as well as against the string: the string pins the shape, the checker pins the validity. A validator, a parser, or a round-trip back through the reader all serve; pick whichever the format already has.

For FHIR primitives that checker is `Hl7.Fhir.Model.<Type>.IsValidValue(value)` (`FhirDateTime`, `Time`, `Date`, `Instant`, …), a public static on the already-referenced `Hl7.Fhir.Base` — one line per emission point.

"Pre-existing" and "out of scope" are reasons not to *fix* invalid output in the change at hand. They are never reasons to write a test asserting the invalid output is correct, or a comment claiming an invariant the code does not hold — quarantine it with a comment pointing at the tracking issue instead.

## Build

- Build `Cql-Sdk.slnf`, not `Cql-Sdk-All.slnx` — the full solution includes submodules you likely don't have access to.
- Any change to build scripts/project files must keep working on both Windows and Unix (Linux/macOS/WSL): maintain matching `.ps1`/`.sh` script pairs, use `Condition="'$(OS)' == 'Windows_NT'"` (or `!=`) rather than assuming an OS, and match directory-name case exactly — Unix filesystems are case-sensitive even though this repo is usually edited on Windows. Avoid platform-specific tools like `flock` (no default on macOS); prefer a portable mechanism like directory-based locking.
- CI skips the full build when every changed file matches an `ignorePatterns` entry in `build/azure-pipelines.yml` (currently `docs/`, any `*.md` file, and `.claude/`). If a PR touching only those also needs CI to actually run (e.g. testing a skill's shell commands), touch a non-ignored file too.

## Dependency version bumps — change `Directory.Packages.props`, and nothing else

External package versions are centrally managed. **Every version lives in the root [`Directory.Packages.props`](Directory.Packages.props)** — that file explains the arrangement in full and is the one place to change a version. Projects carry a bare `<PackageReference Include="Foo" />` with no `Version` attribute; adding one is an error (`NU1008`). Don't go looking in `cql-base.props` or a `.csproj` for a package version, and don't reintroduce one there.

Two things are deliberately *not* centrally managed, so don't move them: `VersionPrefix` (the version we ship, in `cql-sdk.props` and `Demo/cql-demo.props`) and the private `Firely.Cql.Sdk.Integration.Runner` submodule, which opts out via `submodules/Directory.Packages.props` because it is a separate repository. The `firely-cql-sdk-test-corpus` submodule does not opt out: its own `Directory.Packages.props` imports the root one, so its tests build with the SDK's package versions.

**Documentation never restates a package version.** Bumping a version is a one-file change: edit `Directory.Packages.props` and stop. No README, design doc or assessment doc should carry a copy of a pinned version — they point at that file instead, so there is nothing to keep in sync and nothing that can silently drift. If you find a markdown file stating a package version, remove the number and link to `Directory.Packages.props` rather than correcting it.

The one exception is **release notes**, which are a historical record: `docs/releases/release-notes-*.md` and the `docs/releases/vnext/` fragments legitimately name the versions a release shipped or moved between. Never "correct" a version in those.

## Code generation version (`GeneratorToolVersion`)

`GeneratorToolVersion` marks the ELM-to-C# pipeline: `CodeGeneration.NET`, `Cql.Compiler` changes that affect type resolution or emitted expression trees (including `CqlOperatorsBinder` selecting different `ICqlOperators` calls, generic arguments, or conversions), and `ICqlOperators` signature changes that flow into generated call sites. The test is whether identical ELM now produces different C#. `Cql.CqlToElm`-only changes that alter the ELM for a given CQL do not bump this version, even if the resulting C# changes; this boundary was established in [#1595](https://github.com/FirelyTeam/firely-cql-sdk/pull/1595). Record translator changes that affect CQL evaluation results in a `docs/releases/vnext/` fragment under `## Potentially Breaking` or `## Fixes`; the golden generation tests over checked-in ELM verify that the ELM-to-C# pipeline remains stable.

Use semver on the 4-part version: major for changes needing new `LibraryInstanceInvoker` support, minor for non-breaking additions, patch for bug fixes that don't change the generated API. Check that the applicable `LibraryInstanceInvoker_<major>_<minor>.SupportsVersion` (via `MinSupportedGeneratorToolVersion`/`FirstUnsupportedGeneratorToolVersion` in `Cql/Cql.Invocation/Toolkit/Internal/LibraryInvoker.<major>.<minor>.cs`) covers the new version, and add a new invoker if a major bump needs one. **Regenerate every checked-in `*.g.cs` file** (`CoreTests/CSharp`, demo library sets, etc.) in the same PR, then **commit only the files whose content actually changed** — `git checkout` the ones whose sole difference is the embedded `GeneratedCodeAttribute` version header. Checked-in generated files therefore carry a mix of versions, which is fine and intentional: the version is an internal marker, the invoker toolkit accepts any version inside its supported range (see `SupportsVersion` above), and the golden tests normalize it away before comparing. Keeping header-only churn out of the commit is what makes the PR diff reviewable — a real change to one library shouldn't hide inside ninety files that differ by one line each. The exception is a bump that moves the invoker's minimum supported version past the version in a checked-in file's header — in practice a major bump with a new invoker. The invoker reads each library type's `GeneratedCodeAttribute` and skips a library outside its range, so such a file is committed with its new header even when nothing else changed. Put those header-only changes in a commit of their own, separate from the content changes, so the content diff stays reviewable.

The `*.g.cs` files are not the only generated artifact carrying that version. `Demo/Measures.dqm-content-qicore-2025` also vendors library resources into the `Firely.Cql.Sdk.Integration.Runner` submodule (`IntegrationRunner/Resources/libraries/*.json`), and those JSONs embed the **compiled assembly the integration runner actually executes** — so a bump that skips them leaves the MADiE run exercising the old generator, and the submodule's `passed.jsonl` describing behavior no longer in `develop`. Regenerate them in the same PR with `dotnet build Demo/Measures.dqm-content-qicore-2025/Measures.dqm-content-qicore-2025.csproj -c Release /p:ElmToolingEnabled=true` (build `Cql/PackagerCLI` in the same configuration first — the `GenerateCSharp` target silently skips when the packager exe is missing), then re-run the integration suite, refresh `passed.jsonl` only when the run is complete and has no unexplained regressions, and bump the submodule pointer here and link the runner PR from this PR's description; follow [write-pr-description](.claude/skills/write-pr-description/SKILL.md) for details. If a complete trustworthy run is blocked, preserve the existing `passed.jsonl` baseline and track the blocker in an issue instead of normalizing coverage loss by replacing the baseline. Unlike the `*.g.cs` header churn, these resources are committed wholesale — the embedded assembly changes in every one of them.

**The generator's tool name has a legacy alias.** Generated library types carry `[GeneratedCode("Hl7.Cql.CodeGeneration.NET", …)]` (`LibrarySetCSharpCodeGenerator.GeneratorToolName`). Generator versions up to 6.0.3.0 wrote `.NET Code Generation` instead (`LegacyGeneratorToolName`), and the invocation toolkit (`CqlLibraryTypeRule`) and the golden-test normalization accept both names. At the first generator version bump that raises `MinSupportedGeneratorToolVersion` above 6.0.3.0, remove the legacy name: the constant, its acceptance in `CqlLibraryTypeRule`, its alternative in `CSharpGenerationGoldenTests.NormalizeGeneratedCodeAttribute`, and its tests in `CqlAssemblyInfoReaderTests`. While 6.0.x stays supported, keep the legacy name: without it the toolkit stops recognizing those libraries, and reports that only at Debug level. The test `LegacyGeneratorToolName_IsStillWrittenByASupportedGeneratorVersion` fails once the minimum passes 6.0.3.0.

## Release notes

Any breaking change (public API, generated C# output, Packager CLI behavior, build/tooling behavior) must be recorded in the same PR that introduces it — not deferred to release time. Add a new fragment file under [docs/releases/vnext/](docs/releases/vnext/README.md#format) (one file per PR, see that folder's README for the naming/format convention) rather than editing the shared `vnext-release-notes.md` (now a static pointer doc — not directly editable), which causes merge conflicts between parallel PRs (see [#1432](https://github.com/FirelyTeam/firely-cql-sdk/issues/1432)). When cutting a release, fragment files under `docs/releases/vnext/` are the sole source — fold them into the versioned release notes, then delete them. See the `cut-release-notes` skill for the full procedure.

## Versioning

The SDK package version uses **EffVer** (Intended Effort Versioning), not SemVer. [docs/versioning.md](docs/versioning.md) is canonical and is deliberately not restated here — read it before deciding a level, and cite its rules rather than precedent (the history is inconsistent: `2.9.1` shipped a breaking change as a patch).

Two rules catch people out, so they are worth carrying here: **a bug fix can force a MESO bump** when it changes CQL evaluation results or `GeneratorToolVersion`, and **public API additions on their own never raise the digit**. `GeneratorToolVersion` is a separate scale that does follow SemVer (see the section above).

## Skills

Task-specific workflows live under `.claude/skills/` and load on demand — invoke them (or let them trigger) rather than expecting this always-loaded file to cover the steps:

- `write-pr-description` — updating a PR description from the full branch history
- `file-github-issue` — issue formatting conventions, and superseding a stale issue with a fresh one
- `pickup-github-ticket` — resolving a ticket number/URL to a branch and picking up work
- `cut-release-notes` — consolidating all pending release-note content (fragment files under `docs/releases/vnext/`) into a versioned release note, then deleting the fragments
- `generate-elm-from-cql` — regenerating ELM JSON after adding CQL test input files
- `generate-svg-from-mermaid` — adding/editing a Mermaid diagram and rendering it to a committed `.svg`
- `run-integration-benchmarks` — running the Integration Runner submodule's BenchmarkDotNet project and comparing against its committed baselines (INTERNAL USE ONLY)
