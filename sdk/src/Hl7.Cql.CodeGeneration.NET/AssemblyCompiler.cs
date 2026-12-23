/*
 * Copyright (c) 2023, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Hl7.Cql.Abstractions;
using Hl7.Cql.Compiler;
using Hl7.Cql.Runtime;

namespace Hl7.Cql.CodeGeneration.NET
{
    internal class AssemblyCompiler
    {
        private static readonly EmitOptions DefaultEmitOptions = new();
        private static readonly CSharpParseOptions CSharpParseOptions = CSharpParseOptions.Default;

        private static readonly string[] AssemblyFileNames = [
            "System.Private.CoreLib.dll",
            "System.Runtime.dll",
            "System.Console.dll",
            "netstandard.dll",

            "System.Text.RegularExpressions.dll", // IMPORTANT!
            "System.Linq.dll",
            // System.Linq.Expressions.dll is intentionally omitted: generated C# no longer uses
            // expression trees — the IR pipeline emits plain C# methods and delegates directly.

            "System.IO.dll",
            "System.Net.Primitives.dll",
            "System.Net.Http.dll",
            "System.Private.Uri.dll",
            "System.Reflection.dll",
            "System.ComponentModel.Primitives.dll",
            "System.Globalization.dll",
            "System.Collections.Concurrent.dll",
            "System.Collections.NonGeneric.dll",
            "Microsoft.CSharp.dll",

            "System.Diagnostics.Tools.dll",
            "System.Diagnostics.Debug.dll",
            "System.Collections.dll",

            "System.ObjectModel.dll",
            "System.ComponentModel.dll",
            "System.ComponentModel.Annotations.dll",
            "System.ComponentModel.TypeConverter.dll",
        ];

        /// <summary>
        /// Cache of <see cref="MetadataReference"/> instances per assembly file path. Creating a
        /// metadata reference parses the assembly metadata, which is expensive when compiling many
        /// small libraries in a row (e.g. one per test assertion), so cache them process-wide.
        /// </summary>
        private static readonly ConcurrentDictionary<string, MetadataReference> MetadataReferenceCache = new();

        private static MetadataReference GetOrCreateMetadataReference(string assemblyPath) =>
            MetadataReferenceCache.GetOrAdd(assemblyPath, static path => MetadataReference.CreateFromFile(path));

        private readonly Lazy<Assembly[]> _referencesLazy;

        public AssemblyCompiler(TypeResolver typeResolver)
        {
            _referencesLazy = new Lazy<Assembly[]>(
                () =>
                {
                    var references = new[]
                        {                                        // @formatter off

                            // Core engine references
                            typeof(Iso8601.DateIso8601),         // Iso8601
                            typeof(CqlDefinitionAttribute),     // Cql.Abstractions
                            typeof(CqlContext),                  // Cql.Runtime

                        }                                        // @formatter on
                        .Select(type => type.Assembly)
                        .Concat(typeResolver.ModelAssemblies)
                        .Distinct()
                        .ToArray();
                    return references;
                });
        }

        public IEnumerable<(ElmLibrary library, AssemblyBinaryWithSourceCode assemblyBinaryWithSourceCode)> CompileEachLibraryToAssemblies(
            IEnumerable<(ElmLibrary library, string csharp)> librariesWithCSharp,
            LibrarySet librarySet,
            DebugSymbolsFormat debugSymbolsFormat = DebugSymbolsFormat.None,
            bool allowInvalidCSharp = false,
            BatchProcessExceptionHandlingStrategyBuilder<(ElmLibrary library, string csharp)>? buildExceptionHandlingStrategy = null)
        {
            Assembly[] assemblyReferences = _referencesLazy.Value;

            // Materialized once: librariesWithCSharp is a lazy, side-effecting iterator in the
            // real ElmToolkit pipeline (it generates each library's C# and logs on every
            // enumeration), so it must not be enumerated more than once here.
            var materialized = librariesWithCSharp.ToList();

            // Looked up by identifier so a dependency can be compiled on demand regardless of
            // where it falls in the original enumeration order (see firely-cql-sdk#1373:
            // relying on that order alone to already guarantee "dependencies come before
            // dependents" turned out not to hold reliably -- ElmToolkit builds this sequence
            // from an ImmutableDictionary.Values enumeration, whose order is hash-bucket-driven
            // and varies per process, not insertion-stable).
            var sourceByIdentifier = materialized.ToDictionary(t => t.library.VersionedLibraryIdentifier, t => t);

            CompileLibrariesInDependencyOrder(librarySet, assemblyReferences, debugSymbolsFormat, sourceByIdentifier, buildExceptionHandlingStrategy, out var results, out var failures);

            return materialized
                .TrySelect(
                    t => (t.library, assemblyBinaryWithSourceCode: GetResultOrThrow(t.library.VersionedLibraryIdentifier, results, failures)),
                    buildExceptionHandlingStrategy,
                    allowInvalidCSharp ? YieldWithoutAssemblyBinary : null);

            ShouldYieldValue<(ElmLibrary library, AssemblyBinaryWithSourceCode assemblyBinaryWithSourceCode)> YieldWithoutAssemblyBinary(
                (ElmLibrary library, string csharp) t) =>
                (
                    t.library,
                    assemblyBinaryWithSourceCode: new AssemblyBinaryWithSourceCode(
                        assemblyBytes: null,
                        sourceCode: t.csharp,
                        sourceCodeFileName: BuildFileName(t.library.VersionedLibraryIdentifier))
                );
        }

        /// <summary>
        /// Compiles all libraries in <paramref name="sourceByIdentifier"/> to assemblies, each one as soon as all of its
        /// dependencies are compiled (or failed), at most four at a time.
        /// </summary>
        /// <remarks>
        /// The number of concurrent compilations is capped because each one holds its compilation, its references and
        /// the emitted assembly in memory at once.
        /// </remarks>
        private void CompileLibrariesInDependencyOrder(
            LibrarySet librarySet,
            Assembly[] assemblyReferences,
            DebugSymbolsFormat debugSymbolsFormat,
            Dictionary<CqlVersionedLibraryIdentifier, (ElmLibrary library, string csharp)> sourceByIdentifier,
            BatchProcessExceptionHandlingStrategyBuilder<(ElmLibrary library, string csharp)>? buildExceptionHandlingStrategy,
            out ConcurrentDictionary<CqlVersionedLibraryIdentifier, AssemblyBinaryWithSourceCode> results,
            out ConcurrentDictionary<CqlVersionedLibraryIdentifier, ExceptionDispatchInfo> failures)
        {
            var concurrentResults = new ConcurrentDictionary<CqlVersionedLibraryIdentifier, AssemblyBinaryWithSourceCode>();
            var concurrentFailures = new ConcurrentDictionary<CqlVersionedLibraryIdentifier, ExceptionDispatchInfo>();
            // One reference per compiled library, shared by every library that includes it, so its
            // assembly is read once rather than once per dependent.
            var libraryReferences = new ConcurrentDictionary<CqlVersionedLibraryIdentifier, MetadataReference>();
            results = concurrentResults;
            failures = concurrentFailures;

            // Under Throw and Break, no library starts after a failure; the policy is otherwise only applied
            // afterwards, in TrySelect, after compiling everything that could still be compiled.
            var continuation = (buildExceptionHandlingStrategy?.Invoke(default) ?? default).ExceptionContinuation;

            var sourceOrder = sourceByIdentifier.Keys.ToArray();
            var dependenciesByIdentifier = new Dictionary<CqlVersionedLibraryIdentifier, CqlVersionedLibraryIdentifier[]>();
            var dependentsByIdentifier = sourceOrder.ToDictionary(
                identifier => identifier,
                _ => new List<CqlVersionedLibraryIdentifier>());
            var sourceDependenciesByIdentifier = new Dictionary<CqlVersionedLibraryIdentifier, CqlVersionedLibraryIdentifier[]>();
            foreach (var identifier in sourceOrder)
            {
                var dependencies = librarySet.GetLibraryDependencies(identifier)
                    .Select(dependency => dependency.VersionedLibraryIdentifier)
                    .Distinct()
                    .ToArray();
                dependenciesByIdentifier[identifier] = dependencies;

                var sourceDependencies = dependencies
                    .Where(sourceByIdentifier.ContainsKey)
                    .ToArray();
                sourceDependenciesByIdentifier[identifier] = sourceDependencies;
                foreach (var dependency in sourceDependencies)
                    dependentsByIdentifier[dependency].Add(identifier);
            }

            // Libraries on a dependency cycle never become ready (Kahn's algorithm), so they are left out and never start.
            var remaining = sourceOrder.ToDictionary(identifier => identifier, identifier => sourceDependenciesByIdentifier[identifier].Length);
            var order = sourceOrder.Where(identifier => remaining[identifier] == 0).ToList();
            for (var i = 0; i < order.Count; i++)
            {
                foreach (var dependent in dependentsByIdentifier[order[i]])
                {
                    if (--remaining[dependent] == 0)
                        order.Add(dependent);
                }
            }

            using var slots = new SemaphoreSlim(Math.Min(4, Environment.ProcessorCount));
            using var stop = new CancellationTokenSource();
            // A library's dependents resume on threads of their own when it finishes, not one after another on the
            // thread that compiled it.
            var finished = order.ToDictionary(
                identifier => identifier,
                _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
            var tasks = order
                .Select(identifier => Task.Run(async () =>
                {
                    try
                    {
                        await Task.WhenAll(sourceDependenciesByIdentifier[identifier].Select(dependency => finished[dependency].Task))
                            .ConfigureAwait(false);
                        await slots.WaitAsync().ConfigureAwait(false);
                        try
                        {
                            if (stop.IsCancellationRequested)
                                return;

                            CompileLibrary(identifier);
                            if (continuation != BatchProcessExceptionContinuation.Continue
                                && concurrentFailures.ContainsKey(identifier))
                            {
                                stop.Cancel();
                            }
                        }
                        finally
                        {
                            slots.Release();
                        }
                    }
                    finally
                    {
                        finished[identifier].SetResult();
                    }
                }))
                .ToArray();
            Task.WaitAll(tasks);

            var stopped = stop.IsCancellationRequested;
            bool isCompleted(CqlVersionedLibraryIdentifier identifier) =>
                concurrentResults.ContainsKey(identifier) || concurrentFailures.ContainsKey(identifier);

            if (stopped)
            {
                // Libraries that never started keep the original failure, so TrySelect cannot mask its diagnostics.
                ExceptionDispatchInfo? firstFailure = null;
                foreach (var identifier in sourceOrder)
                {
                    if (concurrentFailures.TryGetValue(identifier, out firstFailure))
                        break;
                }

                foreach (var identifier in sourceOrder)
                {
                    if (!isCompleted(identifier))
                        concurrentFailures.TryAdd(identifier, firstFailure!);
                }
                return;
            }

            if (!sourceOrder.All(isCompleted))
                throw new InvalidOperationException(
                    $"Circular dependency detected involving one of: {string.Join(", ", sourceOrder.Where(id => !isCompleted(id)))}.");

            void CompileLibrary(CqlVersionedLibraryIdentifier identifier)
            {
                foreach (var dependency in dependenciesByIdentifier[identifier])
                {
                    if (!sourceByIdentifier.ContainsKey(dependency))
                    {
                        concurrentFailures[identifier] = ExceptionDispatchInfo.Capture(
                            new InvalidOperationException(
                                $"No C# source was generated for library '{dependency}', but it's a declared dependency of another library."));
                        return;
                    }
                }

                foreach (var dependency in dependenciesByIdentifier[identifier])
                {
                    if (concurrentFailures.TryGetValue(dependency, out var dependencyFailure))
                    {
                        concurrentFailures[identifier] = dependencyFailure;
                        return;
                    }
                }

                try
                {
                    var self = sourceByIdentifier[identifier];
                    var compiled = CompileNode(self.csharp, libraryReferences, librarySet, self.library, assemblyReferences, debugSymbolsFormat);
                    libraryReferences[identifier] = MetadataReference.CreateFromImage(compiled.AssemblyBytes!);
                    concurrentResults[identifier] = compiled;
                }
                catch (Exception ex)
                {
                    concurrentFailures[identifier] = ExceptionDispatchInfo.Capture(ex);
                }
            }
        }

        private static AssemblyBinaryWithSourceCode GetResultOrThrow(
            CqlVersionedLibraryIdentifier identifier,
            ConcurrentDictionary<CqlVersionedLibraryIdentifier, AssemblyBinaryWithSourceCode> results,
            ConcurrentDictionary<CqlVersionedLibraryIdentifier, ExceptionDispatchInfo> failures)
        {
            if (failures.TryGetValue(identifier, out var edi))
                edi.Throw();
            return results[identifier];
        }

        private static CSharpCompilationOptions CreateCSharpCompilationOptions(
            DebugSymbolsFormat debugSymbolsFormat) =>
            new(
                outputKind: OutputKind.DynamicallyLinkedLibrary,
                optimizationLevel: debugSymbolsFormat == DebugSymbolsFormat.None ? OptimizationLevel.Release : OptimizationLevel.Debug,
                deterministic: true, // see: https://github.com/dotnet/roslyn/blob/main/docs/compilers/Deterministic%20Inputs.md
                sourceReferenceResolver: new SourceFileResolver(ImmutableArray<string>.Empty, null)
            );

        private AssemblyBinaryWithSourceCode CompileNode(
            string librarySourceString,
            IReadOnlyDictionary<CqlVersionedLibraryIdentifier, MetadataReference> libraryReferences,
            LibrarySet librarySet,
            ElmLibrary library,
            IEnumerable<Assembly> assemblyReferences,
            DebugSymbolsFormat debugSymbolsFormat)
        {
            EmbeddedText[]? embeddedTexts = []; // For embedding C# when enabling debug information
            string libraryVersionedIdentifier = library.VersionedLibraryIdentifier;
            var fileName = BuildFileName(libraryVersionedIdentifier);

            if (debugSymbolsFormat != DebugSymbolsFormat.None)
            {
                // Embed C# source code
                var sourceText = SourceText.From(librarySourceString, Encoding.UTF8);
                var embeddedText = EmbeddedText.FromSource(fileName, sourceText);
                embeddedTexts = [embeddedText];
            }

            var librarySyntaxTree = ParseSyntaxTree(librarySourceString, fileName);
            var metadataReferences = new List<MetadataReference>();
            AddNetCoreReferences(metadataReferences);
            foreach (var asm in assemblyReferences)
                metadataReferences.Add(GetOrCreateMetadataReference(asm.Location));

            foreach (var libraryDependency in librarySet.GetLibraryDependencies(libraryVersionedIdentifier!))
            {
                if (libraryReferences.TryGetValue(libraryDependency.VersionedLibraryIdentifier, out var libraryReference))
                {
                    metadataReferences.Add(libraryReference);
                }
                else
                {
                    // Should be structurally unreachable: CompileEachLibraryToAssemblies compiles
                    // dependencies before dependents (CompileLibrariesInDependencyOrder), not by
                    // trusting a pre-computed enumeration order. Fail loudly rather than silently
                    // drop the reference (which used to surface later as a confusing unrelated
                    // CS0103 -- see firely-cql-sdk#1373).
                    throw new InvalidOperationException(
                        $"Library '{libraryVersionedIdentifier}' depends on '{libraryDependency.VersionedLibraryIdentifier}', " +
                        "which has not been compiled yet.");
                }
            }

            var assemblyInfoSourceString = CreateAssemblyInfoSourceString(library);
            var assemblyInfoSourcePath = "AssemblyInfo.cs";
            var assemblyInfoSyntaxTree = ParseSyntaxTree(assemblyInfoSourceString, assemblyInfoSourcePath);

            var compilation = CSharpCompilation.Create($"{libraryVersionedIdentifier!}")
                                               .WithOptions(CreateCSharpCompilationOptions(debugSymbolsFormat))
                                               .WithReferences(metadataReferences)
                                               .AddSyntaxTrees(
                                                   librarySyntaxTree,
                                                   assemblyInfoSyntaxTree
                                               );

            using var codeStream = new MemoryStream();
            MemoryStream? pdbStream = debugSymbolsFormat == DebugSymbolsFormat.PortablePdb ? new MemoryStream() : null;
            using var pdbStreamDisposable = pdbStream as IDisposable;

            var emitOptions = CreateEmitOptions(debugSymbolsFormat);
            var compilationResult = compilation.Emit(codeStream, pdbStream, options: emitOptions, embeddedTexts: embeddedTexts);
            var errors = new List<Diagnostic>();
            var warnings = new List<Diagnostic>();
            if (!compilationResult.Success)
            {
                var sb = new StringBuilder();
                foreach (var diag in compilationResult.Diagnostics)
                {
                    switch (diag.Severity)
                    {
                        case DiagnosticSeverity.Warning:
                            warnings.Add(diag);
                            break;

                        case DiagnosticSeverity.Error:
                            errors.Add(diag);
                            break;

                        case DiagnosticSeverity.Hidden:
                        case DiagnosticSeverity.Info:
                        default:
                            break;
                    }
                    sb.AppendLine(diag.ToString());
                }
                var ex = new InvalidOperationException($"The following compilation errors were detected when compiling {libraryVersionedIdentifier!}:{Environment.NewLine}{sb}");
                ex.Data["Errors"] = errors;
                ex.Data["Warnings"] = warnings;
                ex.Data["SourceCode"] = librarySourceString;
                throw ex;
            }
            var bytes = codeStream.ToArray();
            var debugSymbols = pdbStream?.ToArray();
            var asmData = new AssemblyBinaryWithSourceCode(bytes, new Dictionary<string, string> { { libraryVersionedIdentifier!, librarySourceString } }, debugSymbols);
            return asmData;
        }

        private static string BuildFileName(string libraryVersionedIdentifier) =>
            $"{libraryVersionedIdentifier}.cs";

        private static EmitOptions CreateEmitOptions(DebugSymbolsFormat debugSymbolsFormat)
        {
            var emitOptions = DefaultEmitOptions;
            if (debugSymbolsFormat != DebugSymbolsFormat.None)
                emitOptions = emitOptions.WithDebugInformationFormat((DebugInformationFormat)debugSymbolsFormat);
            return emitOptions;
        }

        private static SyntaxTree ParseSyntaxTree(string text, string path)
        {
            var sourceText = SourceText.From(text, Encoding.UTF8);
            var syntaxTree = SyntaxFactory.ParseSyntaxTree(sourceText, CSharpParseOptions, path);
            return syntaxTree;
        }

        private static string CreateAssemblyInfoSourceString(ElmLibrary library)
        {
            var (name, version) = library.VersionedLibraryIdentifier;
            var versionText = version?.ToString();

            var text = $"[assembly: Hl7.Cql.Abstractions.CqlLibraryAttribute({name.ToString().QuoteString()}, {versionText.QuoteOrNullString()})]";
            if (IsAssemblyVersion(versionText))
                text += $"{Environment.NewLine}[assembly: System.Reflection.AssemblyVersion({versionText!.QuoteString()})]";
            return text;
        }

        // AssemblyVersion takes only major[.minor[.build[.revision]]]: unsigned decimal parts, each below 65535, with
        // nothing around them. Version.TryParse also accepts signs and surrounding whitespace, so the characters are
        // checked first. A library's version can be any string, or none.
        private static bool IsAssemblyVersion(string? version) =>
            version is { Length: > 0 }
            && version.All(c => char.IsAsciiDigit(c) || c == '.')
            && Version.TryParse(version, out var parsed)
            && parsed is { Major: < ushort.MaxValue, Minor: < ushort.MaxValue, Build: < ushort.MaxValue, Revision: < ushort.MaxValue };

        private static void AddNetCoreReferences(List<MetadataReference> metadataReferences)
        {
            var rtPath = Path.GetDirectoryName(typeof(object).Assembly.Location)
                         ?? throw new InvalidOperationException($"Couldn't identify system file path for the System assembly");

            foreach (var assemblyFileName in AssemblyFileNames)
                metadataReferences.Add(GetOrCreateMetadataReference(Path.Combine(rtPath, assemblyFileName)));

        }
    }
}
