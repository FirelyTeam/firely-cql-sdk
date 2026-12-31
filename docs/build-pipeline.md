# CQL Build Pipeline

This document describes the cross-platform build scripts, MSBuild props/targets files, and the Java tooling that together implement the multi-stage CQL-to-measure pipeline used across the repository.

## The Pipeline

The pipeline has three stages, each optionally gated by an MSBuild property:

```text
CQL source files
      │  (CqlToolingEnabled=true → Java CQL-to-ELM CLI)
      ▼
ELM JSON files
      │  (ElmToolingEnabled=true → PackagerCLI)
      ▼
C# source files (+ FHIR resources, when an output directory is set)
      │  (standard dotnet build → Roslyn)
      ▼
.NET assembly (also embedded in each FHIR Library, when those are written)
```

Stage 3 is always active: the generated C# is committed to the repository (for `CoreTests`, in `sdk/tests/Hl7.Cql.CoreTests/CSharp/`), and the normal build compiles it. Stage 1 (CQL → ELM) requires Java and Maven. Stage 2 (ELM → C#) requires the PackagerCLI binary, and writes FHIR resources only when a project sets `ResourcesDirectory`, `LibrariesDirectory` or `MeasuresDirectory`.

## Build Scripts

Two cross-platform build scripts at the repository root drive the multi-stage build interactively or from CI:

| Script | Platform |
|--------|----------|
| `build.ps1` | Windows / PowerShell Core |
| `build.sh` | Linux / macOS / Bash |

### Parameters

**`build.ps1`** (PowerShell):

```powershell
.\build.ps1 [-Framework <net10.0>] [-Configuration <Debug|Release>]
            [-EnableCqlTooling] [-EnableElmTooling]
```

**`build.sh`** (Bash):

```bash
./build.sh [--framework <net10.0>] [--configuration <Debug|Release>]
           [--enable-cql-tooling] [--enable-elm-tooling]
```

`net10.0` is the only framework and the default; the script passes it to MSBuild as `TargetFramework`.

The scripts prompt for what the command line leaves out: for the configuration unless `-Configuration` / `--configuration` is given, and for the code generation stages unless at least one of the two tooling switches is given. There is no switch for "no code generation": a build without it answers that prompt with `1` (None), or runs `dotnet build Cql-Sdk.slnf` directly.

### Examples

```bash
# Build with no code generation (fastest — only compiles C# from committed sources).
# The script asks which code generation stages to run; answer 1 (None).
./build.sh --framework net10.0 --configuration Debug

# Build the core SDK only (Cql-Sdk.slnf), without the script's prompt
dotnet build Cql-Sdk.slnf

# Regenerate ELM from CQL (requires Java + Maven), then build
./build.sh --framework net10.0 --enable-cql-tooling

# Regenerate C# and FHIR resources from ELM (requires PackagerCLI), then build
./build.sh --framework net10.0 --enable-elm-tooling

# Full pipeline: CQL → ELM (Java) → C# + FHIR (PackagerCLI) → assembly
./build.sh --framework net10.0 --enable-cql-tooling --enable-elm-tooling
```

### Two-Phase Build When `ElmToolingEnabled` Is True

When `--enable-elm-tooling` (or `-EnableElmTooling`) is specified, the script performs a **two-phase build**:

1. **Phase 1** — Build `Cql-Sdk.slnf` (core SDK only, without `ElmToolingEnabled`). This ensures `PackagerCLI` and all its dependencies are fully compiled and on disk before any project tries to launch the packager executable.

2. **Phase 2** — Build `Cql-Sdk-All.slnx` with `ElmToolingEnabled=true` and `-maxcpucount:1` (serialised). Because PackagerCLI is already up-to-date from Phase 1, MSBuild skips recompiling it. The `-maxcpucount:1` flag ensures only one `GenerateCSharp` target fires at a time, preventing file-write races when several projects run the packager at once.

## MSBuild Props and Targets Files

### `tools/CqlTooling/packaging-tooling.props`

Located beside the tooling targets it points to. Imported by every project that regenerates ELM or C#, today `CoreTests`, **before** declaring project-specific properties. Defines:

| Property | Default | Description |
|----------|---------|-------------|
| `CqlSolutionDir` | `$(MSBuildThisFileDirectory)../../` | Root of the repository |
| `CqlToolingTargetsDir` | `$(MSBuildThisFileDirectory)` | Directory containing the tooling targets |
| `CqlToolingEnabled` | `false` | Set to `true` to run the Java CQL-to-ELM step |
| `ElmToolingEnabled` | `false` | Set to `true` to run the PackagerCLI ELM-to-C# step |
| `JsonPretty` | `true` | Emit pretty-printed JSON for FHIR resources |
| `PackagerLogFile` | `packager.log` | Packager CLI log output file name |
| `EmbedDebugSymbolsEnable` | `true` (non-Release) | Embed PDB symbols in generated assemblies |

### `tools/CqlTooling/packaging-tooling.Targets.xml`

Also in `tools/CqlTooling/`. Imported by the same projects **after** all other properties are set. It simply forwards to the two tooling targets files:

```xml
<Import Project="$(CqlToolingTargetsDir)CqlTooling.Targets.xml" />
<Import Project="$(CqlToolingTargetsDir)ElmTooling.Targets.xml" />
```

### `tools/CqlTooling/CqlTooling.Targets.xml`

Handles the **CQL → ELM** step using the Java CQL-to-ELM CLI.

**How it works:**

1. A `BeforeTargets="PreBuildEvent"` target named `"Download CQL to ELM CLI"`, gated by `CqlToolingEnabled == true` and a target framework of `net10.0` or none, runs the Maven-based download script (`Java-Dependencies-Download.ps1` on Windows, `.sh` on Unix) to fetch the `cql-to-elm-cli` and `elm-fhir` JARs into `tools/CqlTooling/target/dependency/`. Downloads are cached; Maven is only invoked when the JAR directory is empty. A target `Delete JAR Dependencies` runs the matching clean script after every `Clean`, whether or not `CqlToolingEnabled` is set, so `dotnet clean` removes the downloaded JARs.

2. A second target `GenerateElmFiles` (also `BeforeTargets="PreBuildEvent"`) is gated by:
   - `CqlToolingEnabled == true`
   - `LibrarySet` is non-empty (so only projects that declare a library set run it)
   - Target framework is `net10.0` or unspecified (prevents duplicate runs in multi-targeting)

   It uses incremental build inputs/outputs:
   ```xml
   Inputs="@(CqlFiles)"   <!-- *.cql in $(CqlDirectory) -->
   Outputs="@(CqlFiles->'$(ElmDirectory)/%(FileName).json')"
   ```

   The target first deletes the `*.json` files in `$(ElmDirectory)`, prints `java --version`, and then runs:
   ```
   java -classpath "<tools/CqlTooling/target/dependency>/*" org.cqframework.cql.cql2elm.cli.Main
        -input <CqlDirectory>
        -f JSON
        -output <ElmDirectory>
        -locators true
        -result-types true
        -signatures All
   ```

   Console output is captured and written to `elm-build.log` in the project directory.

   The CLI writes compact JSON, so the `PrettyPrintJsonFiles` inline MSBuild task then reformats each generated ELM file with indentation and CRLF line endings, to keep the files readable and diffable.

3. A `CleanElmFiles` target (runs `AfterTargets="Clean"`, gated by `CqlToolingEnabled == true`) deletes all generated ELM JSON files when `dotnet clean` is run.

**Key properties consumed:**

| Property | Description |
|----------|-------------|
| `CqlDirectory` | Directory containing `*.cql` source files |
| `ElmDirectory` | Output directory for generated `*.json` ELM files |
| `LibrarySet` | Name of the library set (e.g. `CoreTests.HL7`) |

### `tools/CqlTooling/ElmTooling.Targets.xml`

Handles the **ELM → C# + FHIR resources** step using the `PackagerCLI` .NET tool.

**How it works:**

A `BeforeTargets="PreBuildEvent"` target named `GenerateCSharp` is gated by:
- `ElmToolingEnabled == true`
- The `PackagerCLI` binary exists at `packager-cli/Hl7.Cql.Packager/bin/$(Configuration)/$(ToolTargetFramework)/Hl7.Cql.Packager[.exe]`
- Target framework matches `$(ToolTargetFramework)` (defaults to `net10.0`) or is unspecified

The target:
1. **Deletes** all existing files under the project's `CSharp/**/*.cs` and `$(ResourcesDirectory)/*.json` to avoid stale artefacts when CQL definitions are renamed.
2. **Invokes PackagerCLI** with the `elm` sub-command. Each argument is passed only when its property is non-empty:
   ```
   Hl7.Cql.Packager elm
       --override-utc-date-time "1970-01-01T00:00:00Z"   (or $(OverrideUtcDateTime))
       --canonical-root-url <CanonicalRootUrl>
       --elm       <ElmDirectory>
       --cql       <CqlDirectory>
       --cs        <project>/CSharp
       --dll       <DllDirectory>
       --fhir      <ResourcesDirectory>
       --libraries <LibrariesDirectory>
       --measures  <MeasuresDirectory>
       --json-pretty <JsonPretty>
       --profile   <Profile>
       --log-file  <PackagerLogFile>
   ```
3. **Adds** the freshly-generated `CSharp/**/*.cs` files to the MSBuild `Compile` item group so Roslyn compiles them as part of the current project.
4. On **error**, touches the CQL source files (`TouchFiles` target) so the next build retries the generation step.

Cleanup targets (`Delete CSharp`, `Delete Resources`, `Delete Results`) run on `dotnet clean`.

**Key properties consumed:**

| Property | Description |
|----------|-------------|
| `ElmDirectory` | Input ELM JSON files |
| `CqlDirectory` | Input CQL source files (for source mapping) |
| `DllDirectory` | (Optional) Output directory for compiled `.dll` assemblies |
| `ResourcesDirectory` | (Optional) Output directory for generated FHIR `Library` and `Measure` JSON resources |
| `OverrideUtcDateTime` | (Optional) Timestamp written into the FHIR resources; `1970-01-01T00:00:00Z` when empty |
| `JsonPretty` | Pretty-print the FHIR resource JSON; `true` from `tools/CqlTooling/packaging-tooling.props` |
| `PackagerLogFile` | Path for PackagerCLI log output |
| `LibrariesDirectory` | (Optional) FHIR Library output directory, used with `MeasuresDirectory` instead of `ResourcesDirectory` |
| `MeasuresDirectory` | (Optional) FHIR Measure output directory, used with `LibrariesDirectory` |
| `Profile` | (Optional) Profile name passed to the packager |

The target itself sets two values: the C# output directory, always `<project>/CSharp`, and `CanonicalRootUrl`, `https://fire.ly/fhir/`.

### `tools/CqlTooling/pom.xml`

Maven project descriptor used exclusively to download the Java CQL-to-ELM tooling JARs. It declares two dependencies:

| Artifact | Purpose |
|----------|---------|
| `org.cqframework:cql-to-elm-cli` | CQL-to-ELM command-line interface |
| `org.cqframework:elm-fhir` | ELM-to-FHIR conversion support |

The CLI is a JVM application, invoked as `java -classpath ... org.cqframework.cql.cql2elm.cli.Main`.

The version is the `cql.version` property in `pom.xml`, and is repeated in `Java-Dependencies-Vars.ps1` and `Java-Dependencies-Vars.sh`; this document does not restate it. When updating the version you must keep it consistent across:
- `pom.xml`
- `Java-Dependencies-Vars.ps1`
- `Java-Dependencies-Vars.sh`

Maven downloads JARs on first build into `tools/CqlTooling/target/dependency/` and caches them there. Downloads are mutex-protected to handle parallel MSBuild processes safely.

## Configuring a Project

A project that regenerates its ELM or C# follows the pattern `CoreTests` uses:

```xml
<!-- 1. Import shared properties FIRST -->
<Import Project="..\..\..\tools\CqlTooling\packaging-tooling.props" />

<!-- 2. Declare library-set-specific paths -->
<PropertyGroup>
  <LibrarySet>CoreTests.HL7</LibrarySet>
  <CqlDirectory>$(MSBuildProjectDirectory)/Input/ELM/HL7</CqlDirectory>
  <ElmDirectory>$(MSBuildProjectDirectory)/Input/ELM/HL7</ElmDirectory>
  <CSharpDirectory>$(MSBuildProjectDirectory)/CSharp</CSharpDirectory>
</PropertyGroup>

<!-- 3. Import tooling targets LAST -->
<Import Project="..\..\..\tools\CqlTooling\packaging-tooling.Targets.xml" />
```

The `PackagerCLI` project reference ensures the packager binary is built before any `GenerateCSharp` target fires:

```xml
<ProjectReference Include="..\..\..\packager-cli\Hl7.Cql.Packager\Hl7.Cql.Packager.csproj" />
```

The demo projects in [FirelyTeam/firely-cql-sdk-demos](https://github.com/FirelyTeam/firely-cql-sdk-demos) run the same pipeline on the SDK's NuGet packages.

## Further Reading

- [FirelyTeam/firely-cql-sdk-demos](https://github.com/FirelyTeam/firely-cql-sdk-demos) — the demo projects, on the SDK's NuGet packages
- [CQL Packager Reference](cql-packager.md) — all `cql-package` commands, options, and examples
- [Getting Started](getting-started.md) — prerequisites and first steps
- [cqframework/clinical_quality_language](https://github.com/cqframework/clinical_quality_language) — upstream CQL-to-ELM tool (Kotlin-based, runs on the JVM)
