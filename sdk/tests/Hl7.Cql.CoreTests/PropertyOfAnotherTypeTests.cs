/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Reflection;
using Hl7.Cql.Abstractions;
using Hl7.Cql.Abstractions.Infrastructure;
using Hl7.Cql.CodeGeneration.NET.Toolkit.Internal;
using Hl7.Cql.Compiler;
using Hl7.Cql.Exceptions;
using Hl7.Cql.Fhir;
using Hl7.Cql.Runtime.Hosting;
using Hl7.Fhir.Model;
using Microsoft.Extensions.DependencyInjection;
using ElmLibrary = Hl7.Cql.Elm.Library;

namespace CoreTests;

/// <summary>
/// A type resolver gives a property that is declared on the type it is read from or on one of its
/// bases. A resolver of a host that gives a property of another type is told so when the library is
/// built.
/// </summary>
[TestClass]
public class PropertyOfAnotherTypeTests
{
    [TestMethod]
    public void PropertyDeclaredOnADerivedType_IsAnErrorThatNamesTheProperty()
    {
        var services = new ServiceCollection().AddDebugLogging();
        services.AddSingleton<TypeResolver>(new DerivedPropertyTypeResolver());
        using var serviceProvider = ElmToolkitServices.AddCqlCompilerServices(services).BuildServiceProvider(validateScopes: true);
        using var servicesScope = serviceProvider.CreateScope();
        var library = ElmLibrary.LoadFromJson(new FileInfo(Path.Combine("Input", "ELM", "Test", "ProfileModelElementsTest-1.0.0.json")));
        library.statements = [.. library.statements.Where(statement => statement.name is "Coverage Payors" or "Patient")];
        library.includes = [];

        var build = () => servicesScope.ServiceProvider.GetRequiredService<LibraryCodeBuilder>().ProcessLibrary(library);

        build.Should().Throw<CqlException<ExpressionBuildingError>>()
             .Which.Message.Should().Contain($"'{nameof(DerivedCoverage.Extra)}'")
             .And.Contain(typeof(DerivedCoverage).ToString())
             .And.Contain("'payor'");
    }

    private sealed class DerivedCoverage : Coverage
    {
        public ResourceReference? Extra { get; set; }
    }

    private sealed class DerivedPropertyTypeResolver() : FhirTypeResolver(ModelInfo.ModelInspector)
    {
        protected override PropertyInfo? GetPropertyCore(Type type, string propertyName) =>
            type == typeof(Coverage) && propertyName == "payor"
                ? ReflectionUtility.PropertyOf(() => default(DerivedCoverage)!.Extra)
                : base.GetPropertyCore(type, propertyName);
    }
}
