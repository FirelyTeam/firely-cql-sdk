/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using Hl7.Cql.CodeGeneration.NET.Toolkit;
using Hl7.Cql.CodeGeneration.NET.Toolkit.Extensions;
using Hl7.Cql.Fhir;
using Hl7.Cql.Invocation.Toolkit;
using Hl7.Cql.Invocation.Toolkit.Extensions;
using Hl7.Cql.Runtime;

namespace CoreTests;

/// <summary>
/// The reference translator writes the source of <c>collapse null</c> as a null cast to a list of
/// intervals of Any, and types the Collapse the same. The fixture is its ELM for that expression,
/// with and without <c>per</c>; either gives null (Appendix B, Interval Operators, Collapse: "If the
/// source argument is null, the result is null.").
/// </summary>
[TestClass]
public class CollapseNullReferenceElmTests
{
    private static readonly FileInfo FixtureFile = new(Path.Combine("Input", "ELM", "Test", "CollapseNullReferenceTest-1.0.0.json"));

    private static LibrarySetInvoker _librarySetInvoker = null!;
    private static LibraryInvoker _library = null!;

    [ClassInitialize]
    public static void Initialize(TestContext _)
    {
        _librarySetInvoker = new ElmToolkit()
                             .AddElmFiles(new[] { FixtureFile })
                             .CreateLibrarySetInvoker();

        _library = _librarySetInvoker.LibraryInvokers[(CqlVersionedLibraryIdentifier)"CollapseNullReferenceTest-1.0.0"]!;
    }

    [ClassCleanup]
    public static void Cleanup() => _librarySetInvoker?.Dispose();

    [DataTestMethod]
    [DataRow("CollapseNull")]
    [DataRow("CollapseNullPerDay")]
    public void CollapseOfTheNullLiteral_IsNull(string define)
    {
        var result = _library.Invoke<object>(define, FhirCqlContext.ForBundle());

        result.Should().BeNull();
    }
}
