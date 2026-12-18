/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.IO;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;
using Hl7.Cql.CodeGeneration.NET;
using Hl7.Cql.CodeGeneration.NET.Toolkit;
using Hl7.Cql.CodeGeneration.NET.Toolkit.Extensions;
using Hl7.Cql.CodeGeneration.NET.Toolkit.Internal;
using Hl7.Cql.Compiler;
using Hl7.Cql.Compiler.Preprocessing;
using Hl7.Cql.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ElmLibrary = Hl7.Cql.Elm.Library;

namespace Benchmarks;

/// <summary>
/// Measures each stage of going from ELM to .NET assemblies for one measure and the libraries it includes:
/// reading the ELM files, building the definitions (preprocessing and the typed IR), printing the C#, compiling the
/// C# with Roslyn, and the whole path through <see cref="ElmToolkit"/>. Building the definitions edits the ELM in
/// place, so the rows that build them start from freshly read ELM, read outside the measured time.
/// </summary>
[SimpleJob(RunStrategy.Monitoring, launchCount: 1, warmupCount: 2, iterationCount: 5)]
[MemoryDiagnoser]
public class ElmToAssemblyBenchmarks
{
    private const string AllLibraries = "(all)";

    private DirectoryInfo _elmDirectory = null!;
    private ServiceProvider _serviceProvider = null!;
    private AssemblyCompiler _assemblyCompiler = null!;
    private LibrarySetCSharpCodeGenerator _cSharpGenerator = null!;
    private LibrarySet _freshLibrarySet = null!;
    private LibrarySet _builtLibrarySet = null!;
    private CqlDefinitionDictionary _builtDefinitions = null!;
    private (ElmLibrary library, string cSharp)[] _cSharps = null!;
    private HashSet<string>? _compilableLibraries;

    /// <summary>
    /// The measure library compiled, with every library it includes, or <see cref="AllLibraries"/> for every library
    /// in the folder.
    /// </summary>
    [Params("CMS56FHIRFuncStatHipReplacement", AllLibraries)]
    public string TopLibrary { get; set; } = null!;

    [GlobalSetup]
    public void Setup()
    {
        _elmDirectory = FindElmDirectory();
        _serviceProvider = ElmToolkitServices
            .AddCqlCompilerServices(new ServiceCollection()
                .AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance)
                .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>)))
            .AddSingleton<TypeToCSharpConverter>()
            .AddSingleton<LibrarySetCSharpCodeGenerator>()
            .AddSingleton<AssemblyCompiler>()
            .BuildServiceProvider();
        _assemblyCompiler = _serviceProvider.GetRequiredService<AssemblyCompiler>();
        _cSharpGenerator = _serviceProvider.GetRequiredService<LibrarySetCSharpCodeGenerator>();

        if (TopLibrary == AllLibraries)
        {
            // A library in the set does not compile, nor do those that include it: measure the rest.
            _compilableLibraries = new ElmToolkit(batchProcessExceptionContinuation: BatchProcessExceptionContinuation.Continue)
                .AddElmLibraries(ReadLibraries())
                .CompileToAssemblies()
                .GetElmToAssemblyResults()
                .Select(result => (string)result.elmLibrary.VersionedLibraryIdentifier)
                .ToHashSet();
            Console.WriteLine($"// Compilable libraries in the set: {_compilableLibraries.Count}");
        }

        _builtLibrarySet = ReadLibraries();
        _builtDefinitions = BuildDefinitions(_builtLibrarySet);
        _cSharps = _cSharpGenerator.GenerateEachLibraryToCSharp(_builtLibrarySet, _builtDefinitions).ToArray();
    }

    [GlobalCleanup]
    public void Cleanup() => _serviceProvider.Dispose();

    [IterationSetup(Targets = [nameof(Preprocess), nameof(BuildDefinitions), nameof(EndToEnd)])]
    public void ReadFreshLibraries() => _freshLibrarySet = ReadLibraries();

    [Benchmark]
    public int ReadElm() => ReadLibraries().Count;

    [Benchmark]
    public int Preprocess()
    {
        var preprocessor = _serviceProvider.GetRequiredService<LibraryPreprocessorBuilder>().Build(_freshLibrarySet);
        foreach (var library in _freshLibrarySet)
            preprocessor.PreprocessLibrary(library);
        return _freshLibrarySet.Count;
    }

    [Benchmark]
    public int BuildDefinitions() => BuildDefinitions(_freshLibrarySet).Libraries.Count();

    [Benchmark]
    public int PrintCSharp() =>
        _cSharpGenerator.GenerateEachLibraryToCSharp(_builtLibrarySet, _builtDefinitions).Sum(t => t.cSharp.Length);

    [Benchmark]
    public int CompileAssemblies() =>
        _assemblyCompiler.CompileEachLibraryToAssemblies(_cSharps, _builtLibrarySet).Count();

    [Benchmark]
    public int EndToEnd() =>
        new ElmToolkit()
            .AddElmLibraries(_freshLibrarySet)
            .CompileToAssemblies()
            .GetElmToAssemblyResults()
            .Count();

    private LibrarySet ReadLibraries()
    {
        var librarySet = new LibrarySet();
        if (TopLibrary == AllLibraries)
        {
            var libraries = librarySet.LoadLibraries(_elmDirectory.GetFiles("*.json"));
            if (_compilableLibraries is not null)
                return new LibrarySet("", libraries.Where(library => _compilableLibraries.Contains(library.VersionedLibraryIdentifier)).ToArray());
        }
        else
            librarySet.LoadLibraryAndDependencies(_elmDirectory, TopLibrary);
        return librarySet;
    }

    private CqlDefinitionDictionary BuildDefinitions(LibrarySet librarySet)
    {
        using var scope = _serviceProvider.CreateScope();
        var definitions = new CqlDefinitionDictionary();
        foreach (var _ in scope.ServiceProvider.GetRequiredService<LibrarySetCodeBuilder>().BuildEachLibraryDefinitions(librarySet, definitions))
        {
        }

        return definitions;
    }

    private static DirectoryInfo FindElmDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var elm = new DirectoryInfo(Path.Combine(directory.FullName, "Cql", "CoreTests", "Input", "LibrarySets", "dqm-content-qicore-2025", "Elm"));
            if (elm.Exists)
                return elm;
        }

        throw new DirectoryNotFoundException("The dqm-content-qicore-2025 ELM folder was not found above " + AppContext.BaseDirectory);
    }
}
