/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable disable

using Hl7.Cql.Compiler;
using Hl7.Cql.Elm;

namespace CoreTests;

[TestClass]
public class TestElmResolution
{
    [TestMethod]
    public void TestResolveUsing()
    {
        // Arrange
        var (definitions, main) = LoadTestLibrarySet();

        // Act
        definitions.TryResolveDefinition<IncludeDef>(main!, "test", null, out var def).Should().BeTrue();
        def.Should().NotBeNull();
        def!.libraryName.Should().Be("test");
        def.path.Should().Be("TestRetrieveInclude");

        definitions.TryResolveDefinition<IncludeDef>(main!, "testX", null, out var _).Should().BeFalse();
    }

    private static (LibraryDefinitionCache,Library) LoadTestLibrarySet()
    {
        var lset = new LibrarySet();
        lset.LoadLibraryAndDependencies(new DirectoryInfo("Input/ELM/HL7"), "TestRetrieve" );
        var main = lset.GetLibrary("TestRetrieve-1.0.1");
        return (new LibrarySetWithDefinitions(lset).Definitions, main);
    }

    [TestMethod]
    public void TestResolveValueSet()
    {
        // Arrange
        var (definitions, main) = LoadTestLibrarySet();

        // Act
        definitions.TryResolveDefinition<ValueSetDef>(main!, "Pregnancy Test", null, out var def).Should().BeTrue();
        def.Should().NotBeNull();
        def!.name.Should().Be("Pregnancy Test");
        def.id.Should().Be("2.16.840.1.113883.3.464.1003.111.12.1011");

        definitions.TryResolveDefinition<ValueSetDef>(main!, "Xlamydia", null, out var _).Should().BeFalse();
        definitions.TryResolveDefinition<ValueSetDef>(main!, "Pregnancy Test", "test", out var _).Should().BeFalse();
    }

    [TestMethod]
    public void TestResolveQualifiedValueSet()
    {
        // Arrange
        var (definitions, main) = LoadTestLibrarySet();

        // Act
        definitions.TryResolveDefinition<ValueSetDef>(main!, "Chlamydia", "test", out var def).Should().BeTrue();
        def.Should().NotBeNull();
        def!.name.Should().Be("Chlamydia");
        def.id.Should().Be("2.16.840.1.113883.3.464.1003.112.12.1003");

        definitions.TryResolveDefinition<ValueSetDef>(main!, "Xlamydia", "test", out var _).Should().BeFalse();
    }
}
