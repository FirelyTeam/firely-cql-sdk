# Solutions and Projects Overview

This document provides a comprehensive overview of all solutions in the Firely CQL SDK repository and the projects they contain, along with their target framework(s).

## Solutions Summary

The repository contains the following solution files:

1. **Cql-Sdk-All.slnx** - Complete solution including all projects (requires submodule access)
2. **Cql-Sdk.slnf** - Solution filter for core SDK projects (recommended for building)

## All Projects by Solution

| Solution | Project Name | Project Path | Target Framework(s) | Type |
|----------|-------------|--------------|---------------------|------|
| **Cql-Sdk.slnf** | CodeGeneration.NET | sdk/src/Hl7.Cql.CodeGeneration.NET/Hl7.Cql.CodeGeneration.NET.csproj | net10.0 | Library |
| | CoreTests | sdk/tests/Hl7.Cql.CoreTests/Hl7.Cql.CoreTests.csproj | net10.0 | Test |
| | Cql.Abstractions | sdk/src/HL7.Cql.Abstractions/HL7.Cql.Abstractions.csproj | net10.0 | Library |
| | Cql.Compiler | sdk/src/Hl7.Cql.Compiler/Hl7.Cql.Compiler.csproj | net10.0 | Library |
| | Cql.CqlToElm | sdk/src/Hl7.Cql.CqlToElm/Hl7.Cql.CqlToElm.csproj | net10.0 | Library |
| | Cql.Firely | sdk/src/Hl7.Cql.Fhir/Hl7.Cql.Fhir.csproj | net10.0 | Library |
| | Cql.Grammar | sdk/src/Hl7.Cql.CqlToElm.Grammar/Hl7.Cql.CqlToElm.Grammar.csproj | net10.0 | Library |
| | Cql.Invocation | sdk/src/Hl7.Cql.Invocation/Hl7.Cql.Invocation.csproj | net10.0 | Library |
| | Cql.Model | sdk/src/Hl7.Cql.Model/Hl7.Cql.Model.csproj | net10.0 | Library |
| | Cql.Packaging | sdk/src/Hl7.Cql.Packaging/Hl7.Cql.Packaging.csproj | net10.0 | Library |
| | Cql.Runtime | sdk/src/Hl7.Cql.Runtime/Hl7.Cql.Runtime.csproj | net10.0 | Library |
| | CqlToElmTests | sdk/tests/Hl7.Cql.CqlToElm.Tests/Hl7.Cql.CqlToElm.Tests.csproj | net10.0 | Test |
| | Cql | sdk/src/Hl7.Cql/Hl7.Cql.csproj | net10.0 | Library |
| | Elm | sdk/src/Hl7.Cql.Elm/Hl7.Cql.Elm.csproj | net10.0 | Library |
| | Iso8601 | sdk/src/Hl7.Cql.Iso8601/Hl7.Cql.Iso8601.csproj | net10.0 | Library |
| | PackagerCLI | packager-cli/Hl7.Cql.Packager/Hl7.Cql.Packager.csproj | net10.0 | Executable |
| **Cql-Sdk-All.slnx** | *(includes all Cql-Sdk.slnf projects above, plus:)* | | | |
| | Benchmarks | sdk/tests/Hl7.Cql.Benchmarks/Hl7.Cql.Benchmarks.csproj | net10.0 | Executable |
| | CqlSdkExamples | examples/CqlSdkExamples/CqlSdkExamples.csproj | net10.0 | Executable |
| | Hedis.GoldenTests | submodules/firely-cql-sdk-test-corpus/tests/Hedis.GoldenTests/Hedis.GoldenTests.csproj | net10.0 | Test |
| **Tools** (not in solution filters) | XsdToCSharpConverter | tools/XsdToCSharpConverter/XsdToCSharpConverter.csproj | net10.0 | Executable |
| | XsdToCSharpConverterTests | tools/XsdToCSharpConverterTests/XsdToCSharpConverterTests.csproj | net10.0 | Test |

## Framework Target Summary

### Target framework (net10.0)
Every project targets `net10.0` and nothing else:
- All core SDK library projects (Cql.Abstractions, Cql.Runtime, Cql.Invocation, etc.)
- Core test projects (CoreTests, CqlToElmTests)
- Example project (CqlSdkExamples)
- PackagerCLI executable
- Benchmarks
- Tools (XsdToCSharpConverter, XsdToCSharpConverterTests)
- The HEDIS golden tests (Hedis.GoldenTests)

## Build Recommendations

1. **For SDK development**: Use `Cql-Sdk.slnf` - includes core SDK projects only
2. **For the examples or the benchmarks**: build their project directly, for example `dotnet build examples/CqlSdkExamples/CqlSdkExamples.csproj`; it builds the SDK projects it references
3. **Complete build**: Use `Cql-Sdk-All.slnx` (requires submodule access)

## Notes

- **Demo projects**: the demo projects (CLI, Measures.Demo, Measures.Authoring, their tests) live in [FirelyTeam/firely-cql-sdk-demos](https://github.com/FirelyTeam/firely-cql-sdk-demos), on the SDK's NuGet packages
- **Submodules**: The complete solution includes git submodules that may require separate access
- **Build Command**: Always use `dotnet build Cql-Sdk.slnf` for SDK-only builds
- **Target framework**: every project targets `net10.0`
