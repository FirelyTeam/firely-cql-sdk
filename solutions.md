# Solutions and Projects Overview

This document provides a comprehensive overview of all solutions in the Firely CQL SDK repository and the projects they contain, along with their target framework(s).

## Solutions Summary

The repository contains the following solution files:

1. **Cql-Sdk-All.slnx** - Complete solution including all projects (requires submodule access)
2. **Cql-Sdk.slnf** - Solution filter for core SDK projects (recommended for building)
3. **Cql-Sdk-Demos-Examples.slnf** - Solution filter including SDK, the `Demo/` projects, and examples
4. **IntegrationRunner.slnf** - Integration test runner (submodule)
5. **IntegrationRunner-All.sln** - Complete integration runner solution (submodule)

## All Projects by Solution

| Solution | Project Name | Project Path | Target Framework(s) | Type |
|----------|-------------|--------------|---------------------|------|
| **Cql-Sdk.slnf** | CodeGeneration.NET | Cql/CodeGeneration.NET/CodeGeneration.NET.csproj | net10.0 | Library |
| | CoreTests | Cql/CoreTests/CoreTests.csproj | net10.0 | Test |
| | Cql.Abstractions | Cql/Cql.Abstractions/Cql.Abstractions.csproj | net10.0 | Library |
| | Cql.Compiler | Cql/Cql.Compiler/Cql.Compiler.csproj | net10.0 | Library |
| | Cql.CqlToElm | Cql/Cql.CqlToElm/Cql.CqlToElm.csproj | net10.0 | Library |
| | Cql.Firely | Cql/Cql.Firely/Cql.Firely.csproj | net10.0 | Library |
| | Cql.Grammar | Cql/Cql.Grammar/Cql.Grammar.csproj | net10.0 | Library |
| | Cql.Invocation | Cql/Cql.Invocation/Cql.Invocation.csproj | net10.0 | Library |
| | Cql.Model | Cql/Cql.Model/Cql.Model.csproj | net10.0 | Library |
| | Cql.Packaging | Cql/Cql.Packaging/Cql.Packaging.csproj | net10.0 | Library |
| | Cql.Runtime | Cql/Cql.Runtime/Cql.Runtime.csproj | net10.0 | Library |
| | CqlToElmTests | Cql/CqlToElmTests/CqlToElmTests.csproj | net10.0 | Test |
| | Cql | Cql/Cql/Cql.csproj | net10.0 | Library |
| | Elm | Cql/Elm/Elm.csproj | net10.0 | Library |
| | Iso8601 | Cql/Iso8601/Iso8601.csproj | net10.0 | Library |
| | PackagerCLI | Cql/PackagerCLI/PackagerCLI.csproj | net10.0 | Executable |
| **Cql-Sdk-Demos-Examples.slnf** | *(includes all Cql-Sdk.slnf projects above, plus:)* | | | |
| | Benchmarks | Cql/Benchmarks/Benchmarks.csproj | net10.0 | Executable |
| | Cql (Demo) | Demo/Cql/Cql.csproj | net10.0 | Library |
| | Measures.dqm-content-qicore-2025 | Demo/Measures.dqm-content-qicore-2025/Measures.dqm-content-qicore-2025.csproj | net10.0 | Library |
| | CqlSdkExamplesPreview | Examples/CqlSdkExamplesPreview/CqlSdkExamplesPreview.csproj | net10.0 | Executable |
| | CqlSdkExamples | Examples/CqlSdkExamples/CqlSdkExamples.csproj | net10.0 | Executable |
| **IntegrationRunner.slnf** | IntegrationRunner | submodules/Firely.Cql.Sdk.Integration.Runner/IntegrationRunner/IntegrationRunner.csproj | net10.0 | Test |
| | CodeGen | submodules/Firely.Cql.Sdk.Integration.Runner/CodeGen/CodeGen.csproj | net10.0 | Executable |
| **Cql-Sdk-All.slnx** | *(includes all above projects)* | | | |
| **Tools** (not in solution filters) | XsdToCSharpConverter | tools/XsdToCSharpConverter/XsdToCSharpConverter.csproj | net10.0 | Executable |
| | XsdToCSharpConverterTests | tools/XsdToCSharpConverterTests/XsdToCSharpConverterTests.csproj | net10.0 | Test |

## Framework Target Summary

### Target framework (net10.0)
The following projects target both .NET 8 and .NET 10:
- All core SDK library projects (Cql.Abstractions, Cql.Runtime, Cql.Invocation, etc.)
- Core test projects (CoreTests, CqlToElmTests)
- Example projects (CqlSdkExamples, CqlSdkExamplesPreview)
- PackagerCLI executable

### .NET 10 Only
The following projects target .NET 10 only:
- The `Demo/` projects (Cql, Measures.dqm-content-qicore-2025)
- Benchmarks
- Tools (XsdToCSharpConverter, XsdToCSharpConverterTests)
- Integration test projects (IntegrationRunner, CodeGen)

## Build Recommendations

1. **For SDK development**: Use `Cql-Sdk.slnf` - includes core SDK projects only
2. **For the `Demo/` projects and examples**: Use `Cql-Sdk-Demos-Examples.slnf` - includes SDK + `Demo/` projects + examples
3. **For integration testing**: Use `IntegrationRunner.slnf` in the submodules/Firely.Cql.Sdk.Integration.Runner directory
4. **Complete build**: Use `Cql-Sdk-All.slnx` (requires submodule access)

## Notes

- **Demo projects**: the demo projects (CLI, Measures.Demo, Measures.Authoring, their tests) live in [FirelyTeam/firely-cql-sdk-demos](https://github.com/FirelyTeam/firely-cql-sdk-demos), on the SDK's NuGet packages
- **Submodules**: The complete solution includes git submodules that may require separate access
- **Build Command**: Always use `dotnet build Cql-Sdk.slnf` for SDK-only builds
- **Target framework**: every project targets `net10.0`
