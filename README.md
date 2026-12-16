[![Build Status](https://dev.azure.com/firely/firely-net-sdk/_apis/build/status%2FFirelyTeam.firely-cql-sdk?repoName=FirelyTeam%2Ffirely-cql-sdk&branchName=develop)](https://dev.azure.com/firely/firely-net-sdk/_build/latest?definitionId=143&repoName=FirelyTeam%2Ffirely-cql-sdk&branchName=develop)

## Introduction

This is NCQA's and Firely's official support SDK for working with [CQL][cql-spec] on the Microsoft .NET (dotnet) platform. It contains an engine for executing ELM,
and/or turning the contents of an ELM file into a .NET assembly so it can be called statically.

The engine has been tested by running it against the current NCQA HEDIS measures and CMS measures.
There is quite some variation in how CQL is written and interpreted,
so it is likely at this early stage that there will be deviations from other engines currently available.

## Target Frameworks

The SDK targets **.NET 10 (LTS)**, for the performance of its runtime and BCL (especially in LINQ, which CQL relies on heavily). All SDK packages (Hl7.Cql.\*) ship a single `net10.0` asset.

Applications running on a later .NET version can consume that asset as usual; applications on .NET 8 or earlier cannot, and must upgrade.

## Release Notes

This is release version 2.20.0 of the engine.

The release notes at [firely-cql-sdk/releases](https://github.com/FirelyTeam/firely-cql-sdk/releases) for each major version document changes and known issues.

## Versioning

This SDK uses **[EffVer](https://jacobtomlinson.dev/effver/)** (Intended Effort Versioning), not Semantic Versioning. Version numbers tell you how much work an upgrade will cost, not what kind of change it contains:

| `MACRO.MESO.MICRO` | What it means for you |
| --- | --- |
| **MACRO** | A new engine generation, or an upgrade needing significant time — the release notes say which. |
| **MESO** | Some small effort may be required — check the release notes' migration steps. |
| **MICRO** | Nothing to do; upgrade the package reference. |

Notably, a **MESO** bump can carry a change that SemVer would call a patch — a corrected calculation whose results move, or a code-generator change requiring you to regenerate `*.g.cs`. Conversely, **API additions on their own never raise the digit**, since they cost existing consumers nothing; a release that adds API may still be MESO for some other reason.

Pre-release packages keep standard SemVer 2.0 suffixes — `2.15.0-alpha.1`, `-beta.1`, `-rc.1` — so NuGet orders them below the final release and will not install them unless you ask for them explicitly (`--prerelease`).

Full rules, including where this deviates from EffVer as published: [docs/versioning.md](docs/versioning.md).

The `1.x` line only ever had release candidates and never a final release; new work targets `2.x`.

## Getting Started

- Read the [Getting Started guide](docs/getting-started.md) included in the repository.
- Explore the [Examples](Examples/CqlSdkExamples/) for runnable code samples covering packaging and invocation.
- There is a great presentation on the engine from [DevDays 2023](https://youtu.be/CkTbgfbttJc).
- The [CQL Engine Architecture](docs/cql-engine-architecture.md) document with background on the design.
- The [Toolkit Services Dependency Diagrams](docs/dependency-diagrams.md) showing the internal dependencies of the CQL SDK toolkit services.
- The [Technical README](docs/technical-readme.md) for maintainers contains implementation details and target-framework information.
- The demo projects in [FirelyTeam/firely-cql-sdk-demos](https://github.com/FirelyTeam/firely-cql-sdk-demos), which run CQL measures on the SDK's NuGet packages the way a consumer does.
- The [CQL Build Pipeline](docs/build-pipeline.md) guide covering the build scripts, Java CQL-to-ELM tooling, and PackagerCLI MSBuild targets that regenerate the SDK's test ELM and C#.

### Quick Start: Invoking CQL

The recommended way to execute CQL from .NET is through the **Invocation Toolkit** (`Hl7.Cql.Invocation`). It handles compiling CQL through ELM to .NET assemblies and exposes a clean API for invoking definitions. Never call generated library classes directly — doing so bypasses caching, version checking, and context management.

```csharp
using Hl7.Cql.CqlToElm;
using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.CqlToElm.Toolkit.Extensions;
using Hl7.Cql.Fhir;
using Hl7.Cql.Invocation.Toolkit.Extensions;
using Microsoft.Extensions.Logging;

var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());

// Define inline CQL (or load from files/FHIR resources)
var cql = (CqlLibraryString)"""
    library HelloWorldLib version '1.0.0'
    define "HelloWorld" : 'Hello from CQL!'
    """;

// Compile and create an invoker
using var invoker = new CqlToolkit(loggerFactory)
    .AddCqlLibraries(cql)
    .CreateLibrarySetInvoker();

// Execute a CQL definition
var context = FhirCqlContext.WithDataSource();
var result = invoker.InvokeLibraryDefinition(context, cql.LibraryIdentifier, "HelloWorld");
Console.WriteLine(result); // Hello from CQL!
```

This path translates CQL with the .NET CQL-to-ELM translator, which is not production ready (see [Hl7.Cql.CqlToElm](Cql/Cql.CqlToElm/README.md)). For production use, generate ELM with the Java tooling and load it with `ElmToolkit`, as described in the [Invocation Toolkit README](Cql/Cql.Invocation/README.md#invoke-from-elm-files).

See the [Examples](Examples/CqlSdkExamples/) project for more complete samples including parameters, function arguments, FHIR resource loading, and caching.

## SDK Packages

This SDK consists of the following packages:

### Core Packages

- **Hl7.Cql**: The main package providing complete CQL engine functionality
- **HL7.Cql.Abstractions**: Core interfaces and abstractions used throughout the SDK
- **Hl7.Cql.Runtime**: Runtime execution engine for CQL expressions
- **Hl7.Cql.Compiler**: ELM to a typed intermediate representation (IR)
- **Hl7.Cql.Invocation**: High-level APIs for invoking CQL libraries and expressions. This is the **recommended entry point** for applications that need to execute CQL — it manages assembly loading, version checking, context lifecycle, and result enumeration. Always use this package instead of calling generated library classes directly.

### Integration & Data Packages

- **Hl7.Cql.Fhir**: FHIR integration layer
- **Hl7.Cql.Model**: Model definitions and metadata
- **Hl7.Cql.Packaging**: CQL packaging functionality

### Conversion & Code Generation

- **Hl7.Cql.CqlToElm**: CQL to ELM conversion (early development, not production-ready)
- **Hl7.Cql.CodeGeneration.NET**: C# code generation from the IR, and compilation to .NET assemblies
- **Hl7.Cql.Elm**: ELM abstractions and utilities

### Support Packages

- **Hl7.Cql.CqlToElm.Grammar**: CQL grammar definitions using ANTLR4
- **Hl7.Cql.Iso8601**: ISO 8601 date/time handling

### Tools

- **Hl7.Cql.Packager** (`cql-package`): Command-line tool for packaging CQL/ELM into FHIR resources and .NET assemblies

## External Dependencies

Every external package this SDK depends on, and the exact version it is pinned to, is listed in one
place: [`Directory.Packages.props`](Directory.Packages.props) in the repository root. Consult that file
rather than this README — it is what the build actually uses, so it cannot be out of date.

The dependency most likely to matter to you is the Firely .NET SDK (`Hl7.Fhir.Base` and `Hl7.Fhir.R4`),
since a host that references it directly needs a version at or above the one we pin. It is held in the
`FirelyNetVersion` property at the top of that file.

## Pre-release NuGet Packages

During development, pre-releases will appear on Firely's GitHub Package feed. To use these packages you must add `https://nuget.pkg.github.com/FirelyTeam/index.json` to your NuGet sources:

- Get a Personal Access token (PAT) from [github.com][github-pat] with scope `read:packages`

- Next open a console on your machine and run `dotnet nuget add source --name github --username <USERNAME> --password <PAT> https://nuget.pkg.github.com/FirelyTeam/index.json`

`USERNAME`: your username on GitHub
`PAT`: your Personal access token with at least the scope `read:packages`

Further information can be found in [docs/getting-started.md](docs/getting-started.md).

## Testing

### Running the tests

**Test Categories:**

- **Unit tests**: `CoreTests` and `CqlToElmTests`
- **Integration tests**: `Hedis.GoldenTests` (in the private `firely-cql-sdk-test-corpus` submodule)
- **Excluded**: `XsdToCSharpConverterTests` (internal tooling)

```bash
# Unit tests
dotnet test Cql/CoreTests/CoreTests.csproj -c Debug
dotnet test Cql/CqlToElmTests/CqlToElmTests.csproj -c Debug
```

**CI/CD Testing:**
Testing is fully integrated into the Azure Pipelines CI/CD workflow. A single Build stage compiles the
solution once, then the Test stage runs these jobs in parallel:

- `TestNet10`: `CoreTests` and `CqlToElmTests`
- `TestHedisNet10`: `Hedis.GoldenTests`, and the translator census over HEDIS

See [build/README.md](build/README.md) for complete CI/CD testing documentation and configuration details.

## Support

We actively monitor the issues coming in through the GitHub repository at [https://github.com/FirelyTeam/firely-cql-sdk/issues](https://github.com/FirelyTeam/firely-cql-sdk/issues). You are welcome to register your bugs and feature suggestions there. For questions and broader discussions, we use the [.NET FHIR Implementers chat][netsdk-zulip] and [CQL chat][cql-zulip] on Zulip.

## Contributing

We are welcoming contributions!

If you want to participate in this project, we're using [Git Flow][nvie] for our branch management. Please submit PRs with changes against the `develop` branch.

Development is done against the `develop` branch. Please refer to our [Git Branching and Workflow Guidelines](https://github.com/FirelyTeam/firely-cql-sdk/wiki/Git-Branching-and-Workflow-Guidelines) on the wiki for detailed guidelines on git branching and naming conventions.

[cql-spec]: https://cql.hl7.org/
[netsdk-zulip]: https://chat.fhir.org/#narrow/stream/dotnet
[cql-zulip]: https://chat.fhir.org/#narrow/stream/179220-cql
[nvie]: http://nvie.com/posts/a-successful-git-branching-model/
[github-pat]: https://github.com/settings/tokens
