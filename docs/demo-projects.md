# Demo Projects

The demo projects live in their own repository, [FirelyTeam/firely-cql-sdk-demos](https://github.com/FirelyTeam/firely-cql-sdk-demos). They run CQL measures through the SDK the way a consumer does, on the SDK's NuGet packages: a command-line runner, the demo measures, a small authoring sandbox, and tests that evaluate a demo measure. That repository's README covers building them, running a measure and adding one.

The `Demo/` folder in this repository holds the project that runs the CQL-to-measure pipeline over the `dqm-content-qicore-2025` library set. The MSBuild tooling that pipeline uses (CQL to ELM through the Java translator, ELM to C# and FHIR `Library` resources through the .NET PackagerCLI) lives in `tools/CqlTooling/`, because the SDK's own tests use it too.

This document describes the `Demo/` folder, the pipeline stages, and how a measure project is configured. For details on the build scripts, MSBuild props/targets files, and Java tooling, see [CQL Build Pipeline](build-pipeline.md).

## 1. Prerequisites

Before building the `Demo/` projects you need:

| Tool | Minimum version | Notes |
|------|-----------------|-------|
| .NET SDK | 10.0 | The SDK targets `net10.0` |
| JDK | 21+ | Required only when `CqlToolingEnabled=true` |
| [Apache Maven](https://maven.apache.org/install.html) | 3.9+ | Downloads CQL-to-ELM CLI JARs from Maven Central |
| PowerShell Core (`pwsh`) | 7+ | Required on Windows; Bash equivalents cover Linux/macOS |

> **Note:** JDK and Maven are only required if you want to regenerate ELM from CQL source. The repository already contains pre-generated ELM files, so a plain `dotnet build` works without Java.

## 2. Structure

```text
Demo/
├── cql-demo.props              # Shared MSBuild properties for the Demo projects
└── Measures.dqm-content-qicore-2025/  # CMS DQM Content QICore 2025 measures
```

The tooling it imports through `packaging-tooling.props` and `packaging-tooling.Targets.xml` at the repository root:

```text
tools/CqlTooling/
├── CqlTooling.Targets.xml          # MSBuild target: invoke Java CQL-to-ELM CLI
├── ElmTooling.Targets.xml          # MSBuild target: invoke PackagerCLI (ELM → C# + FHIR)
├── pom.xml                         # Maven descriptor: declares CQL-to-ELM JAR dependencies
├── Java-Dependencies-Vars.ps1/sh   # Version constants (CQL CLI version, paths)
├── Java-Dependencies-Download.ps1/sh # Downloads JARs via Maven (mutex-protected)
└── Java-Dependencies-Clean.ps1/sh  # Removes downloaded JARs
```

`Measures.dqm-content-qicore-2025` writes its C# into its own `CSharp/` folder, and its FHIR `Library` and `Measure` resources into the integration runner submodule (`submodules/Firely.Cql.Sdk.Integration.Runner/IntegrationRunner/Resources/`), which runs them.

Source CQL and pre-generated ELM files live outside the Demo projects, under `Cql/CoreTests/Input/LibrarySets/`:

```text
Cql/CoreTests/Input/LibrarySets/
├── Demo/
│   ├── Cql/      # CQL source files
│   └── Elm/      # Pre-generated ELM JSON files (checked in)
├── dqm-content-qicore-2025/
│   ├── Cql/
│   ├── Elm/
│   ├── Extracted/  # CMS56 attachments; Extracted/CSharp is a golden file
│   └── Replaced/   # The packaged CMS56 Library resource
├── README.dqm-content-qicore-2025.md
└── sync-dqm-2025.ps1
```

`Cql/CoreTests/Input/LibrarySets/Demo` is the CQL and ELM of the demo measures. No project in `Demo/` builds it any more; the SDK's tests (`CoreTests`, the translator census in `CqlToElmTests`) read it as input. `Examples/CqlSdkExamples/input/Demo` holds a copy of one measure from it, `BCSEHEDISMY2022` and the libraries it includes; that copy is not regenerated with the set, so refresh it by hand when the set's CQL or ELM changes.

## 3. The Pipeline

The pipeline has three stages, each optionally gated by an MSBuild property:

```text
CQL source files
      │  (CqlToolingEnabled=true → Java CQL-to-ELM CLI)
      ▼
ELM JSON files
      │  (ElmToolingEnabled=true → PackagerCLI)
      ▼
C# source files + FHIR Library resources
      │  (standard dotnet build → Roslyn)
      ▼
.NET assembly (embedded in FHIR Library binary attachment)
```

Stage 3 is always active: the C# files are committed to the repository (`Measures.dqm-content-qicore-2025/CSharp/`), and the assembly is built by the normal MSBuild compilation step. The FHIR resources stage 2 writes go to the integration runner submodule, not to this repository. Stage 1 (CQL → ELM) requires Java and Maven, and stage 2 (ELM → C# + FHIR) requires the PackagerCLI binary.

## 4. Build Scripts and Tooling

The pipeline is driven by two cross-platform build scripts at the repository root (`build.ps1` / `build.sh`) and a set of MSBuild props/targets files. Full details — script parameters, examples, two-phase build behaviour, all target file properties, and the Maven `pom.xml` — are documented in [CQL Build Pipeline](build-pipeline.md).

Quick reference:

```bash
# Build with no code generation (uses committed sources)
./build.sh --framework net10.0 --configuration Debug

# Full pipeline: CQL → ELM (Java) → C# + FHIR (PackagerCLI) → assembly
./build.sh --framework net10.0 --enable-cql-tooling --enable-elm-tooling
```

## 5. Configuring a Measure Project

A measure project (here `Measures.dqm-content-qicore-2025`) follows this pattern:

```xml
<!-- 1. Import shared properties FIRST -->
<Import Project="..\..\packaging-tooling.props" />

<!-- 2. Declare library-set-specific paths -->
<PropertyGroup>
  <LibrarySet>dqm-content-qicore-2025</LibrarySet>
  <LibrarySetRoot>$(CqlSolutionDir)Cql/CoreTests/Input/LibrarySets/$(LibrarySet)</LibrarySetRoot>
  <CqlDirectory>$(LibrarySetRoot)/Cql</CqlDirectory>
  <ElmDirectory>$(LibrarySetRoot)/Elm</ElmDirectory>
  <CSharpDirectory>$(MSBuildProjectDirectory)/CSharp</CSharpDirectory>
  <LibrariesDirectory>$(CqlSolutionDir)/submodules/Firely.Cql.Sdk.Integration.Runner/IntegrationRunner/Resources/libraries</LibrariesDirectory>
  <MeasuresDirectory>$(CqlSolutionDir)/submodules/Firely.Cql.Sdk.Integration.Runner/IntegrationRunner/Resources/measures</MeasuresDirectory>
</PropertyGroup>

<!-- 3. Import tooling targets LAST -->
<Import Project="..\..\packaging-tooling.Targets.xml" />
```

The `PackagerCLI` project reference ensures the packager binary is built before any `GenerateCSharp` target fires:

```xml
<ProjectReference Include="..\..\Cql\PackagerCLI\PackagerCLI.csproj" />
```

To run a measure and print its results, use the command-line runner in [firely-cql-sdk-demos](https://github.com/FirelyTeam/firely-cql-sdk-demos).

## 6. Further Reading

- [FirelyTeam/firely-cql-sdk-demos](https://github.com/FirelyTeam/firely-cql-sdk-demos) — the demo projects, on the SDK's NuGet packages
- [Getting Started](getting-started.md) — prerequisites, building the SDK, and the invocation toolkit
- [CQL Build Pipeline](build-pipeline.md) — build scripts, MSBuild targets, and Java tooling details
- [CQL Engine Architecture](cql-engine-architecture.md) — internal design and the compilation pipeline
- [CQL Packager Reference](cql-packager.md) — all `cql-package` commands, options, and examples
- [`PackagerCLI` source](../Cql/PackagerCLI/) — the .NET tool that drives ELM → C# + FHIR conversion
- [cqframework/clinical_quality_language](https://github.com/cqframework/clinical_quality_language) — upstream Java CQL-to-ELM tool
