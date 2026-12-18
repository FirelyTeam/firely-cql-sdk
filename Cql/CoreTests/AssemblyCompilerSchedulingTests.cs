/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using System.Collections.Concurrent;
using Hl7.Cql.Abstractions;
using Hl7.Cql.CodeGeneration.NET;
using Hl7.Cql.Compiler;
using Hl7.Cql.Elm;
using Hl7.Cql.Fhir;
using Hl7.Cql.Runtime;

namespace CoreTests;

/// <summary>
/// <see cref="AssemblyCompiler"/> compiles each library once its dependencies are compiled, and passes a dependency's
/// failure on to every library that includes it.
/// </summary>
[TestClass]
public class AssemblyCompilerSchedulingTests
{
    private const string Invalid = "this is not C#";

    [TestMethod]
    public void Compile_LibrariesThatIncludeOthers_CompileAgainstTheirDependencies()
    {
        var sources = new[]
        {
            Source("Top", "public static class Top { public static int Value => Middle.Value + 1; }", "Middle"),
            Source("Middle", "public static class Middle { public static int Value => Bottom.Value + 1; }", "Bottom"),
            Source("Bottom", "public static class Bottom { public static int Value => 1; }"),
            Source("Alone", "public static class Alone { public static int Value => 1; }"),
        };

        var compiled = Compile(sources, BatchProcessExceptionContinuation.Throw, failures: null);

        compiled.Select(c => c.library.identifier.id).Should().BeEquivalentTo("Top", "Middle", "Bottom", "Alone");
        compiled.Should().OnlyContain(c => c.assemblyBinaryWithSourceCode.AssemblyBytes != null);
    }

    [TestMethod]
    public void Compile_ContinueAfterAFailure_PassesTheFailureOnToEveryLibraryThatIncludesIt()
    {
        var sources = new[]
        {
            Source("Measure", "public static class Measure { public static int Value => Shared.Value; }", "Shared"),
            Source("Shared", Invalid),
            Source("Other", "public static class Other { public static int Value => 1; }"),
            Source("OtherMeasure", "public static class OtherMeasure { public static int Value => Other.Value; }", "Other"),
        };
        var failures = new ConcurrentDictionary<string, Exception>();

        var compiled = Compile(sources, BatchProcessExceptionContinuation.Continue, failures);

        compiled.Select(c => c.library.identifier.id).Should().BeEquivalentTo("Other", "OtherMeasure");
        failures.Keys.Should().BeEquivalentTo("Measure", "Shared");
        failures["Measure"].Should().BeSameAs(failures["Shared"]);
        failures["Shared"].Message.Should().Contain("CS");
    }

    [TestMethod]
    public void Compile_ThrowAfterAFailure_ThrowsThatFailureForTheLibrariesThatNeverStarted()
    {
        // Every library depends on the one that fails, so none of them can start; each must report that failure,
        // not that its dependency was never compiled.
        var sources = new[]
        {
            Source("Last", "public static class Last { public static int Value => Next.Value; }", "Next"),
            Source("Next", "public static class Next { public static int Value => Broken.Value; }", "Broken"),
            Source("Broken", Invalid),
        };

        var compile = () => Compile(sources, BatchProcessExceptionContinuation.Throw, failures: null);

        compile.Should().Throw<Exception>().Which.Message.Should().Contain("CS").And.NotContain("has not been compiled");
    }

    private static List<(Library library, AssemblyBinaryWithSourceCode assemblyBinaryWithSourceCode)> Compile(
        (Library library, string csharp)[] sources,
        BatchProcessExceptionContinuation continuation,
        ConcurrentDictionary<string, Exception>? failures)
    {
        var librarySet = new LibrarySet("", sources.Select(s => s.library).ToArray());
        var compiler = new AssemblyCompiler(FhirTypeResolver.Default);
        return compiler
            .CompileEachLibraryToAssemblies(
                sources,
                librarySet,
                buildExceptionHandlingStrategy: _ => new(
                    continuation,
                    (source, exception, _) => failures?.TryAdd(source.library.identifier.id, exception)))
            .ToList();
    }

    private static (Library library, string csharp) Source(string name, string csharp, params string[] includes) =>
        (new Library
        {
            identifier = new VersionedIdentifier { id = name, version = "1.0.0" },
            schemaIdentifier = new VersionedIdentifier { id = "urn:hl7-org:elm", version = "r1" },
            includes = includes.Length == 0
                ? null
                : includes.Select(include => new IncludeDef { localIdentifier = include, path = include, version = "1.0.0" }).ToArray(),
        }, csharp);

    private static CqlVersionedLibraryIdentifier Identifier(string name) =>
        CqlVersionedLibraryIdentifier.ParseFromIdentifierAndVersion(name, "1.0.0");
}
