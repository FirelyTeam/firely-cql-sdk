# 5. Build and Test

Parent document: [../copilot-instructions.md](../copilot-instructions.md)

## 5.0. Table of Contents

- [5. Build and Test](#5-build-and-test)
- [5.0. Table of Contents](#50-table-of-contents)
- [5.1. General Build Requirements](#51-general-build-requirements)
- [5.2. Cross-Platform Compatibility](#52-cross-platform-compatibility)
- [5.3. Code Generation Version Management](#53-code-generation-version-management)
- [5.4. Generating ELM Files from CQL](#54-generating-elm-files-from-cql)
- [5.5. Running Integration Runner Benchmarks](#55-running-integration-runner-benchmarks)

## 5.1. General Build Requirements

5.1.1 **Always use `Cql-Sdk.slnf` to build the solution** - This is because `Cql-Sdk-All.slnx` contains submodules to which you do not have access to

5.1.2 Always run `dotnet build` to validate changes

5.1.3 Run relevant tests after modifications

5.1.4 CI skips the full build when every changed file matches an `ignorePatterns` entry in `build/azure-pipelines.yml` (currently `docs/`, any `*.md` file, and `.claude/`). If a PR touching only those also needs CI to actually run (e.g. testing a skill's shell commands), touch a non-ignored file too.

5.1.4 Check that new projects are included in solution files (`*.sln`)

5.1.5 The HEDIS census baselines (`HEDIS/Census/hedis.known-pass.txt`, `HEDIS/Census/hedis.known-compile.txt`, and `HEDIS/Census/hedis.known-parity.txt`) live in the `submodules/firely-cql-sdk-test-corpus` submodule, not in `Cql/CqlToElmTests/Input/Census/`. When a translator change moves the HEDIS census, commit the refreshed baselines in [FirelyTeam/firely-cql-sdk-test-corpus](https://github.com/FirelyTeam/firely-cql-sdk-test-corpus) and bump the submodule pointer in the same SDK PR. See the [corpus README](https://github.com/FirelyTeam/firely-cql-sdk-test-corpus#readme) for how to refresh the corpus itself.

5.1.6 The HEDIS corpus is NCQA-licensed and confidential: never put a HEDIS library or definition name in this public repository, its PRs, issues, or CI logs. The census attaches no HEDIS report and gives counts only.

## 5.2. Cross-Platform Compatibility

5.2.1 **CRITICAL**: Any changes to build scripts or project files MUST work on both Windows and non-Windows operating systems (Linux, macOS, WSL)

### 5.2.2. Requirements for Script Changes

5.2.2.1 **Always maintain both PowerShell (.ps1) and Bash (.sh) script variants** with equivalent functionality

5.2.2.2 Use OS-conditional logic in MSBuild targets: `Condition="'$(OS)' == 'Windows_NT'"` for Windows, `Condition="'$(OS)' != 'Windows_NT'"` for Unix

5.2.2.3 Ensure Bash scripts are executable: `chmod +x script.sh`

5.2.2.4 Test changes on both platforms when possible, or verify OS-conditional logic is correct

### 5.2.3. Requirements for Path Changes

5.2.3.1 **Use correct case for all directory paths** - Unix filesystems are case-sensitive

5.2.3.2 Verify paths match actual directory names exactly (e.g., `Input/ELM/HL7` not `input/elm/hl7`)

5.2.3.3 Avoid hardcoded path separators - use MSBuild properties like `$(MSBuildThisFileDirectory)`

5.2.3.4 Test that paths work on case-insensitive (Windows) and case-sensitive (Unix) filesystems

### 5.2.4. Platform-Specific Considerations

5.2.4.1 **Executable extensions**: Windows uses `.exe`, Unix does not - handle conditionally

5.2.4.2 **Line endings**: Git should handle automatically, but be aware of CRLF (Windows) vs LF (Unix)

5.2.4.3 **Shell availability**: Use `pwsh` for PowerShell, `bash` for Bash - don't assume shell locations

5.2.4.4 **File locking**: Use portable mechanisms (e.g., directory-based locking with `mkdir`) instead of platform-specific tools like `flock` (not available on macOS by default)

## 5.3. Code Generation Version Management

5.3.1 **What counts as a code generation change**: `GeneratorToolVersion` marks the ELM-to-C# pipeline. The test is whether identical ELM now produces different C#. Changes in `Cql.CqlToElm` that alter the ELM for a given CQL do not bump this version, even if the resulting C# changes; this boundary was established in [#1595](https://github.com/FirelyTeam/firely-cql-sdk/pull/1595). Record translator changes that affect CQL evaluation results in a `docs/releases/vnext/` fragment under `## Potentially Breaking` or `## Fixes`; the golden generation tests over checked-in ELM verify that the ELM-to-C# pipeline remains stable. Pipeline changes that require a version update include:
5.3.1.1 Changes in `CodeGeneration.NET` (the C# writer itself)

5.3.1.2 Changes in `Cql.Compiler` that affect type resolution or the expression trees emitted for the same ELM — for example, `CqlOperatorsBinder` selecting a different `ICqlOperators` method or overload (e.g., binding `Coalesce<T>` instead of `CoalesceValueTypes<T>`), changed generic type arguments, or changed conversions

5.3.1.3 Changes to `ICqlOperators` signatures or constraints that flow into generated call sites

5.3.2 **When modifying C# code generation logic, always update the `LibrarySetCSharpCodeGenerator.GeneratorToolVersion`**:
5.3.2.1 **Locate the version**: The version is hardcoded in `Cql/CodeGeneration.NET/_CODE GENERATOR VERSION_.cs` as `GeneratorToolVersion`

5.3.2.2 **Apply semantic versioning**:
5.3.2.2.1 **Major version** (x.0.0.0): Breaking changes to generated code that require new `LibraryInstanceInvoker` support

      5.3.2.2.2 **Minor version** (x.y.0.0): Non-breaking additions like new attributes or functionality

      5.3.2.2.3 **Patch version** (x.y.z.0): Bug fixes that don't change the generated API

5.3.2.3 **Check compatibility**: Ensure the applicable `LibraryInstanceInvoker_<major>_<minor>.SupportsVersion` covers the new version (check `MinSupportedGeneratorToolVersion` and `FirstUnsupportedGeneratorToolVersion` in `Cql/Cql.Invocation/Toolkit/Internal/LibraryInvoker.<major>.<minor>.cs`)

5.3.2.4 **Create new invoker if needed**: For major version changes, a new `LibraryInstanceInvoker_X_Y` may be required

5.3.2.5 **Regenerate checked-in generated code, but commit only real changes**: The version is embedded in every checked-in `*.g.cs` file via `GeneratedCodeAttribute` (e.g., `CoreTests/CSharp`, Demo library sets). Regenerate these libraries as part of the same pull request, then revert (`git checkout`) every file whose sole difference is that version header, committing only the files whose content actually changed. Checked-in generated files therefore carry a mix of versions, which is intentional: the version is an internal marker, the invoker toolkit accepts any version within its supported range (see 5.3.2.3), and the golden tests normalize it away before comparing. This keeps the pull request diff reviewable instead of burying one real change in dozens of one-line header updates. The exception is a bump that moves the invoker's minimum supported version past the version in a checked-in file's header — in practice a major bump with a new invoker (see 5.3.2.4). The invoker reads each library type's `GeneratedCodeAttribute` and skips a library outside its range, so such a file is committed with its new header even when nothing else changed. Put those header-only changes in a commit of their own, separate from the content changes, so the content diff stays reviewable

5.3.2.6 **Regenerate the integration runner's vendored resources too**: `Demo/Measures.dqm-content-qicore-2025` writes library resources into the `Firely.Cql.Sdk.Integration.Runner` submodule (`IntegrationRunner/Resources/libraries/*.json`). Those JSON files embed the **compiled assembly the integration runner actually executes**, so a version bump that skips them leaves the MADiE run exercising the old generator and the submodule's `passed.jsonl` describing behavior that is no longer in `develop`. Regenerate them in the same pull request with `dotnet build Demo/Measures.dqm-content-qicore-2025/Measures.dqm-content-qicore-2025.csproj -c Release /p:ElmToolingEnabled=true` — build `Cql/PackagerCLI` in the same configuration first, because the `GenerateCSharp` target silently skips when the packager executable is missing — then re-run the integration suite, refresh `passed.jsonl` only when the run is complete and has no unexplained regressions, and bump the submodule pointer in `firely-cql-sdk` and link the runner PR from this PR's description; follow [write-pr-description](../../.claude/skills/write-pr-description/SKILL.md) for details. If a complete trustworthy run is blocked, preserve the existing `passed.jsonl` baseline and track the blocker in an issue instead of normalizing coverage loss by replacing the baseline. Unlike the `*.g.cs` header churn described in 5.3.2.5, these resources are committed wholesale, since the embedded assembly changes in every one of them

5.3.2.7 **Examples**:
5.3.2.7.1 Adding `CqlFunctionParameterAttribute` → Minor version increment (3.0.0.0 → 3.1.0.0)

      5.3.2.7.2 Changing method signatures → Major version increment (3.0.0.0 → 4.0.0.0)

      5.3.2.7.3 Fixing identifier normalization → Patch version increment (3.0.0.0 → 3.0.1.0)

      5.3.2.7.4 Binder emits a different `ICqlOperators` method for the same CQL (e.g., `CoalesceValueTypes<T>` → `Coalesce<T>`) → Patch version increment (5.1.0.0 → 5.1.1.0)

5.3.3 **Drop the legacy generator tool name at the next version bump**: Generated library types carry `[GeneratedCode("Hl7.Cql.CodeGeneration.NET", …)]` (`LibrarySetCSharpCodeGenerator.GeneratorToolName`). Generator versions up to 6.0.3.0 wrote `.NET Code Generation` instead (`LegacyGeneratorToolName`), and the invocation toolkit (`CqlLibraryTypeRule`) and the golden-test normalization accept both names. At the first generator version bump that raises `MinSupportedGeneratorToolVersion` above 6.0.3.0, remove the legacy name: the constant, its acceptance in `CqlLibraryTypeRule`, its alternative in `CSharpGenerationGoldenTests.NormalizeGeneratedCodeAttribute`, and its tests in `CqlAssemblyInfoReaderTests`. While 6.0.x stays supported, keep the legacy name: without it the toolkit stops recognizing those libraries, and reports that only at Debug level. The test `LegacyGeneratorToolName_IsStillWrittenByASupportedGeneratorVersion` fails once the minimum passes 6.0.3.0.

## 5.4. Generating ELM Files from CQL

5.4.1 Follow the shared procedure in [generate-elm-from-cql](../../.claude/skills/generate-elm-from-cql/SKILL.md) to regenerate ELM JSON after adding or changing CQL input files (e.g. in `Cql/CoreTests/Input/ELM/HL7`).

## 5.5. Running Integration Runner Benchmarks

5.5.1 Follow the shared procedure in [run-integration-benchmarks](../../.claude/skills/run-integration-benchmarks/SKILL.md) to run the `Firely.Cql.Sdk.Integration.Runner` submodule's BenchmarkDotNet project, append a new dated file to its `IntegrationRunner.Benchmarks/baselines/` folder, and compare against the most recent prior baseline.

5.5.2 Compare medians, not means, and scope the run to match the baseline being compared against — a full unfiltered run spans 1000+ cases and can take hours.
