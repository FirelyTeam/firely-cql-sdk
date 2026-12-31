## Potentially Breaking

- **Build tooling** — `Demo/` is removed from the repository, with its `Measures.dqm-content-qicore-2025` project and
  `Demo/cql-demo.props`; the demo projects live in
  [FirelyTeam/firely-cql-sdk-demos](https://github.com/FirelyTeam/firely-cql-sdk-demos). The
  `Cql-Sdk-Demos-Examples.slnf` solution filter is removed too: build `examples/CqlSdkExamples` or `sdk/tests/Hl7.Cql.Benchmarks`
  from their own project files, or use `Cql-Sdk-All.slnx`. `docs/demo-projects.md` is replaced by
  [docs/build-pipeline.md](../../build-pipeline.md). ([#2129](https://github.com/FirelyTeam/firely-cql-sdk/pull/2129))
- **Packager CLI** — The development launch profiles that read the NCQA and HEDIS staging folders are removed, with the
  `NcqaBuildArtifactsDir`, `Hedis2025StagingDir` and `MeasuresDqmContentQiCoreDemoDir` properties in
  `PackagerCLI.csproj`. The installed `cql-package` tool is unchanged.
  ([#2129](https://github.com/FirelyTeam/firely-cql-sdk/pull/2129))
