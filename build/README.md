# Build and CI/CD Pipeline Documentation

This directory contains Azure Pipelines configuration for building, testing, and deploying the Firely CQL SDK, which targets .NET 10 (LTS).

## Files

### `azure-pipelines.yml`
Main pipeline configuration that orchestrates the complete CI/CD process with the following stages:

1. **checkSkipStage**: Runs the shared `check-skip-stage.yml` template, which checks whether every changed file matches an ignore pattern (`docs/`, any `*.md` file, `.claude/`) and skips the build if so
2. **Build**: Builds the solution once, packages the NuGet packages and signs them (on release tags only)
3. **Test**: Parallel jobs `TestNet10`, `TestHedisNet10` and `RunExamples` that download build artifacts or build from source, followed by the `CompareTestResults` summary job
4. **deployToGitHub**: Deploys to GitHub Packages (non-PR builds only)
5. **deployToNuget**: Deploys to NuGet.org (release tags only)

### `variables.yml`
Centralized variables used across pipeline configurations:
- `buildConfiguration`: Build configuration (Release)
- `vmImage`: VM image for build agents (windows-latest)
- `DOTNET_CORE_SDK`: .NET SDK version (10.0.x)
- API keys for package deployment
- **Test project configuration**:
  - `unitTestProjects`: Unit test projects (CoreTests, CqlToElmTests)
  - `hedisIntegrationTestProjects`: HEDIS golden tests (Hedis.GoldenTests, in the private test corpus submodule)

  `XsdToCSharpConverterTests` is in neither list, so the pipeline does not run it.

### `build-test-sign.yml`
Reusable Azure Pipelines template that implements an optimized build-once, test-parallel workflow:

**Build Stage** (single job):
- Installs the .NET 10 SDK
- Caches Java dependencies (Maven) to avoid redundant downloads
- Restores NuGet packages and builds the entire solution once
- Packages NuGet packages
- Signs the NuGet packages using Azure Trusted Signing (conditionally - only on release tags)
- Publishes build artifacts for test jobs

**Test Stage** (parallel jobs):
- **TestNet10**: Downloads artifacts, tests CoreTests/CqlToElmTests on .NET 10
- **TestHedisNet10**: Downloads artifacts, tests Hedis.GoldenTests and runs the translator census over HEDIS on .NET 10
- **RunExamples**: Builds and runs every example in `Examples/CqlSdkExamples`, on Windows and on Linux
- **CompareTestResults**: Reports the results of `TestNet10` and `TestHedisNet10` in one place

Each test job only installs the .NET SDK version it needs, maximizing efficiency.

## Pipeline Architecture

### Stage Dependencies

```
┌─────────────────────────────────────────────────────────────────┐
│                      checkSkipStage                             │
└─────────────────────────────────────────────────────────────────┘
                              │
                              ▼
┌─────────────────────────────────────────────────────────────────┐
│               Build, Sign & Package Stage                       │
│  • Restore NuGet packages                                       │
│  • Build solution                                               │
│  • Pack NuGet packages (on same agent - no restore needed!)     │
│  • Sign the NuGet packages (release tags only)                  │
│  • Publish artifacts                                            │
└─────────────────────────────────────────────────────────────────┘
                              │
                              ▼
┌─────────────────────────────────────────────────────────────────┐
│                    Test Stage                                   │
│  ┌───────────┐ ┌───────────┐ ┌─────────────┐                    │
│  │ TestNet10 │ │ TestHedis │ │ RunExamples │                    │
│  │           │ │ Net10     │ │ (Win, Linux)│                    │
│  └───────────┘ └───────────┘ └─────────────┘                    │
│                       (run in parallel)                         │
│  CompareTestResults (after TestNet10 and TestHedisNet10)        │
└─────────────────────────────────────────────────────────────────┘
                              │
                              ▼
┌─────────────────────────────────────────────────────────────────┐
│                 Deploy to GitHub / NuGet                        │
└─────────────────────────────────────────────────────────────────┘
```

**Key Benefits of This Architecture**:
- **Single build** - Solution is built exactly once, not duplicated across jobs
- **Java dependency caching** - Maven dependencies cached to avoid redundant downloads
- **Conditional signing** - Packages signed only on release tags (not on PR or branch builds), saving ~12 minutes on those builds
- **Optimized SDK installation** - Each test job only installs the .NET version it needs
- **Maximum test parallelization** - All test jobs start simultaneously after build completes
- **Build artifacts shared** - Test jobs download pre-built artifacts instead of rebuilding
- **All tests gate deployment** - Cannot deploy unless all test jobs succeed

## Testing

### Overview
The SDK targets .NET 10 (LTS). The `build-test-sign.yml` template implements a build-once, test-parallel workflow: a single Build stage compiles the solution once, then parallel Test jobs run against its artifacts.

### Test Project Configuration

All test project specifications are centralized in `variables.yml`:

**Unit Tests** (`unitTestProjects`):
- `Cql/CoreTests/CoreTests.csproj` - Core SDK unit tests
- `Cql/CqlToElmTests/CqlToElmTests.csproj` - CQL to ELM conversion tests

**HEDIS Golden Tests** (own parallel job):
- `submodules/firely-cql-sdk-test-corpus/tests/Hedis.GoldenTests/Hedis.GoldenTests.csproj` - compiles the Java ELM of the HEDIS corpus to C# and assemblies

**Excluded Tests** (not run in pipeline):
- `tools/XsdToCSharpConverterTests/XsdToCSharpConverterTests.csproj` - Internal tool tests

### Pipeline Integration

The `Build` and `Test` stages in `azure-pipelines.yml` use the template with parameters from `variables.yml`:

```yaml
- template: build-test-sign.yml
  parameters:
    dotNetCoreVersion: $(DOTNET_CORE_SDK)
    unitTestProjects: $(unitTestProjects)
    hedisIntegrationTestProjects: $(hedisIntegrationTestProjects)
    buildConfiguration: $(buildConfiguration)
    checkoutSubmodules: 'true'
    shouldSign: ${{ ... }}  # true only for release tags
    buildStageDependsOn: checkSkipStage
    buildStageCondition: ...
    # Additional signing parameters...
```

### Modifying Test Configuration

To add, remove, or change test projects, edit `variables.yml`:

```yaml
variables:
  unitTestProjects: |
    Cql/CoreTests/CoreTests.csproj
    Cql/CqlToElmTests/CqlToElmTests.csproj
    # Add new unit test projects here
  
  hedisIntegrationTestProjects: |
    submodules/firely-cql-sdk-test-corpus/tests/Hedis.GoldenTests/Hedis.GoldenTests.csproj
    # Add new HEDIS golden test projects here
```

### Usage

Testing is fully integrated into `azure-pipelines.yml` and runs automatically on every build (unless only documentation changed). The Build stage completes first, then the Test jobs execute in parallel, providing fast feedback.

#### Running Tests Locally

**Test specific projects**:
```bash
dotnet test Cql/CoreTests/CoreTests.csproj
dotnet test Cql/CqlToElmTests/CqlToElmTests.csproj
dotnet test submodules/firely-cql-sdk-test-corpus/tests/Hedis.GoldenTests/Hedis.GoldenTests.csproj
```

**Test entire solution**:
```bash
dotnet build Cql-Sdk.slnf --configuration Release
dotnet test Cql-Sdk.slnf --configuration Release --no-build
```

### What the Template Does

The `build-test-sign.yml` template creates a two-stage pipeline optimized for efficiency:

**Build Stage** (single job):
- Installs the .NET 10 SDK
- Caches Java dependencies using `Cache@2` task with `tools/CqlTooling/pom.xml` as cache key
- Restores NuGet packages
- Builds entire solution targeting net10.0
- Packages NuGet packages with proper version suffix
- Conditionally signs the NuGet packages using Azure Trusted Signing (`shouldSign` parameter)
- Publishes two test artifacts (see below)

#### Test Artifacts

The build stage produces two separate artifacts for the test stage:

**`TestPublishOutput`** (for CoreTests / CqlToElmTests):
- Created via `dotnet publish --no-build`, producing a flat directory (`net10.0/`) with all DLLs and dependencies.
- Test agents run `dotnet test` directly on the published `*Tests.dll` files — **no MSBuild or NuGet resolution needed at test time**. This avoids the risk of `dotnet test --no-build` on a `.csproj` silently producing no output when SDK targets can't resolve on the agent.

**`BuildOutput`** (for the HEDIS tests):
- Contains the `bin/` and `obj/` directories from the source tree, overlaid onto a fresh checkout on the test agent.
- The HEDIS tests run `dotnet test --no-build` on their `.csproj` files and read the corpus from the private test corpus submodule, so they need the original source tree layout.

#### Why Test Jobs Need `checkout: self`

Several test projects locate test data by walking up the directory tree from the working directory to find the solution root:

- **CoreTests**: `LibrarySetsDirs` walks up to the solution directory, then accesses `Cql/CoreTests/Input/LibrarySets/dqm-content-qicore-2025/Elm/` and `Cql/CoreTests/Input/LibrarySets/Demo/` for ELM test data.
- **Hedis.GoldenTests** and the HEDIS census walk up to the repository root to find `submodules/firely-cql-sdk-test-corpus/HEDIS/`.

Because of this, all test jobs use `checkout: self` to ensure the source tree (including `Cql/CoreTests/Input/LibrarySets/` and submodule directories) is present at runtime, even though the actual test binaries come from pre-built artifacts.

**Test Stage** (parallel jobs):

**Job 1: TestNet10**
- Checks out source tree (for `Cql/CoreTests/Input/LibrarySets/` directory access)
- Installs only .NET 10 SDK
- Downloads `TestPublishOutput` artifact (published DLLs)
- Runs `dotnet test` on `*Tests.dll` for .NET 10
- Publishes test results as "Tests on .NET 10"

**Job 2: TestHedisNet10**
- Checks out source tree **with submodules** (for the private test corpus, which holds the HEDIS corpus and its golden tests)
- Installs only .NET 10 SDK
- Downloads `BuildOutput` artifact (bin/obj overlaid onto source tree)
- Runs `dotnet test --no-build` on `Hedis.GoldenTests.csproj` for .NET 10, then the translator census with the HEDIS row
- Publishes test results as "HEDIS Golden Tests on .NET 10" and "Translator census over HEDIS on .NET 10"

**Job 3: RunExamples**
- Runs once on Windows and once on Linux
- Checks out the source tree and installs only .NET 10 SDK; it builds the examples from source, so it needs neither build artifact
- Runs `Examples/run-examples.ps1` (Windows) or `Examples/run-examples.sh` (Linux), which fail when an example exits with a non-zero code

**Job 4: CompareTestResults**
- Runs after `TestNet10` and `TestHedisNet10`, whatever their results
- Reports the result of each in one place
- Only prints a report; the stage fails through the jobs it reports on, not through this one

### Benefits

- ✅ **Single Build**: Solution built once, artifacts shared with test jobs
- ✅ **Java Dependency Caching**: Maven dependencies cached to avoid redundant downloads across builds
- ✅ **Conditional Signing**: Packages signed only on release tags (~12 min saved on other builds)
- ✅ **Optimized SDK Installation**: Each test job installs only the .NET version it needs
- ✅ **Maximum Test Parallelization**: The test jobs execute simultaneously after build
- ✅ **Comprehensive Testing**: Unit tests + HEDIS golden-parity tests + the examples on Windows and Linux
- ✅ **Signed Artifacts**: NuGet packages signed using Azure Trusted Signing on release tags
- ✅ **Fast Feedback**: Parallel execution minimizes total pipeline time
- ✅ **Deployment Gating**: All tests must pass before packages are deployed

### Test Results

Test results are published with distinct titles for easy identification:
- **Tests on .NET 10** - CoreTests and CqlToElmTests
- **HEDIS Golden Tests on .NET 10** - Hedis.GoldenTests
- **Translator census over HEDIS on .NET 10** - the translator census with the HEDIS row

The `CompareTestResults` job reports the status of `TestNet10` and `TestHedisNet10` after they complete.

### Azure Trusted Signing

The pipeline uses Azure Trusted Signing to sign the NuGet packages, through the `codesign-nuget-package-using-trusted-signing.yml` template of FirelyTeam/azure-pipeline-templates:

**Conditional Signing**: Signing is only performed when the `shouldSign` parameter is `true`:
- ✅ Release tags (`refs/tags/v*`, e.g. `v2.20.0`)
- ❌ Every other build, pull requests and `develop` included (signing skipped to save ~12 minutes)

**What is signed**: every `*.nupkg` in the `NuGetPackages` staging directory, after packing. The external template does the signing, with no `dotnet sign` step in this repository.

**Configuration** (set in `azure-pipelines.yml`):
- Service Connection: `AzureTrustedSigningPrincipal`
- Endpoint: `https://weu.codesigning.azure.net/`
- Account: `FirelyCodeSigning`
- Certificate Profile: `FirelyCodeSigning`

### Current Status

**Status**: ✅ **Active** - Optimized build-once, test-parallel pipeline

The pipeline executes in two stages:

**Build Stage** (single job):
- ✅ Builds the solution once
- ✅ Caches Java dependencies (Maven)
- ✅ Packages NuGet packages
- ✅ Signs the packages conditionally (release tags only)
- ✅ Publishes build artifacts

**Test Stage** (parallel jobs):
- ✅ TestNet10 - CoreTests/CqlToElmTests on .NET 10
- ✅ TestHedisNet10 - Hedis.GoldenTests and the HEDIS census on .NET 10
- ✅ RunExamples - the examples on Windows and Linux
- ✅ CompareTestResults - one report over `TestNet10` and `TestHedisNet10`

All test jobs must succeed before deployment stages run. This ensures:
- Unit and HEDIS test validation
- Signed packages ready for distribution (when signing is enabled)

### Troubleshooting

**Issue**: Tests pass locally but fail on the agent, or on a newer runtime
- **Solution**: The runtime, not just the target framework, can change behavior. Check for:
  - Breaking changes in the runtime the agent resolved (`dotnet --list-runtimes`)
  - Dependencies with different versions
  - System.Text.Json serialization differences

**Issue**: "Framework not found" error
- **Solution**: Ensure the required .NET SDK is installed
  - The pipeline template installs the .NET 10 SDK
  - Locally: `dotnet --list-sdks` to verify installation
  - Download from: https://dotnet.microsoft.com/download

**Issue**: Signing fails
- **Solution**: Signing runs in the `codesign-nuget-package-using-trusted-signing.yml` template of FirelyTeam/azure-pipeline-templates. Check that the `AzureTrustedSigningPrincipal` service connection is authorized and that the signing parameters in `azure-pipelines.yml` are filled in

**Issue**: Signing is skipped unexpectedly
- **Solution**: Signing only runs on release tags (`refs/tags/v*`)
  - Check the `shouldSign` parameter in azure-pipelines.yml
  - PR and branch builds intentionally skip signing to save time

**Issue**: Java dependencies downloading on every build
- **Solution**: The pipeline uses `Cache@2` task to cache Maven dependencies
  - Cache key is based on `tools/CqlTooling/pom.xml`
  - If pom.xml changes, cache is invalidated and dependencies are re-downloaded
  - Check cache hit/miss in the "Cache Java dependencies" step output

**Issue**: NuGet pack fails with "PackageVersion string specified 'build-YYYYMMDD-N' is invalid"
- **Solution**: Use `buildProperties: VersionSuffix=...` instead of `versioningScheme: byEnvVar`
  - Correct format generates: `1.0.0-build-YYYYMMDD-N` (valid SemVer)
  - Incorrect format generates: `build-YYYYMMDD-N` (invalid)

## Microsoft Best Practices

This implementation follows Microsoft's recommendations for CI/CD:

1. **Target framework**: Uses `<TargetFrameworks>net10.0</TargetFrameworks>`, centrally in `cql-base.props`
2. **Parallel Execution**: Leverages Azure Pipelines jobs to run the test suites simultaneously
3. **Separate Results**: Per-suite test results aid in debugging
4. **SDK Management**: Installs the .NET SDK each job needs before building/testing
5. **SemVer-valid pre-release suffixes**: Uses VersionSuffix for preview builds (e.g., `1.0.0-build-20260118-1`). This concerns NuGet's suffix grammar only — the SDK version itself uses EffVer, see [docs/versioning.md](../docs/versioning.md)
6. **Code Signing**: Uses Azure Trusted Signing for secure assembly signing

## Additional Resources

- [Azure Pipelines YAML schema](https://learn.microsoft.com/en-us/azure/devops/pipelines/yaml-schema)
- [Azure Trusted Signing](https://learn.microsoft.com/en-us/azure/trusted-signing/)
- [.NET 10 Release Notes](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-10)
- [NuGet Package Versioning](https://learn.microsoft.com/en-us/nuget/concepts/package-versioning)
