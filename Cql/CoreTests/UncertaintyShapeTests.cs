/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Abstractions.Infrastructure;
using Hl7.Cql.CodeGeneration.NET.Toolkit.Internal;
using Hl7.Cql.Compiler;
using Hl7.Cql.Compiler.Preprocessing;
using Hl7.Cql.Compiler.Uncertainty;
using Hl7.Cql.CqlToElm;
using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.CqlToElm.Toolkit.Extensions;
using Hl7.Cql.Elm;
using Hl7.Cql.Operators;
using Hl7.Cql.Runtime.Hosting;
using Expression = Hl7.Cql.Elm.Expression;
using List = Hl7.Cql.Elm.List;
using Tuple = Hl7.Cql.Elm.Tuple;

namespace CoreTests;

/// <summary>
/// Which values the compiler finds can hold an uncertainty. The analysis is off by default, so these tests turn on
/// <see cref="CodeBuilderSettings.UncertainIntegers"/>.
/// </summary>
[TestClass]
public class UncertaintyShapeTests
{
    private static readonly string[] FixtureLibraries = ["UncertaintyShapesSharedTest-1.0.0", "UncertaintyShapesTest-1.0.0"];

    /// <summary>The shape of every definition in the fixture <c>UncertaintyShapesTest</c>; null where it has none.</summary>
    private static readonly Dictionary<string, string?> ExpectedShapes = new()
    {
        ["Duration"] = "Uncertain",
        ["Difference"] = "Uncertain",
        ["Age"] = "Uncertain",
        ["Plain"] = null,

        ["Sum of Two"] = "Uncertain",
        ["Negated"] = "Uncertain",
        ["Halved"] = "Uncertain",
        ["Remainder"] = null,
        ["Divided"] = null,
        ["As Text"] = null,
        ["Compared"] = null,
        ["Threshold Used"] = null,

        ["If"] = "Uncertain",
        ["Case"] = "Uncertain",
        ["Case With Uncertain Comparand"] = null,
        ["Coalesced"] = "Uncertain",
        ["Coalesced List"] = "Uncertain",
        ["Choice"] = "Any",
        ["Choice As Integer"] = "Uncertain",
        ["Choice As String"] = null,
        ["Null Test"] = null,

        ["Tuple"] = "Tuple{nested: Tuple{range: Uncertain}, range: Uncertain}",
        ["Tuple Uncertain Element"] = "Uncertain",
        ["Tuple Plain Element"] = null,
        ["Tuple Nested Element"] = "Uncertain",

        ["List"] = "List<Uncertain>",
        ["List First"] = "Uncertain",
        ["List Item"] = "Uncertain",
        ["List Max"] = "Uncertain",
        ["List Sum"] = "Uncertain",
        ["List Count"] = null,
        ["List Average"] = null,
        ["List Distinct"] = "List<Uncertain>",
        ["List Flattened"] = "List<Uncertain>",
        ["List Union"] = "List<Uncertain>",
        ["List Tail"] = "List<Uncertain>",
        ["List Single"] = "Uncertain",
        ["Interval"] = null,
        ["Interval Start"] = null,

        ["Query of Uncertain"] = "List<Uncertain>",
        ["Query Return"] = "List<Uncertain>",
        ["Query Return Plain"] = null,
        ["Query Tuples"] = "List<Tuple{range: Uncertain}>",
        ["Query Of Tuples"] = "List<Uncertain>",
        ["Query Of Tuples Plain"] = null,
        ["Query Let"] = "List<Uncertain>",
        ["Query Let Unused"] = null,
        ["Query Two Sources"] = "List<Tuple{B: Uncertain}>",
        ["Query Two Sources Return"] = "List<Uncertain>",
        ["Query With"] = null,
        ["Query Singleton"] = "Uncertain",
        ["Query Sort By Element"] = "List<Tuple{range: Uncertain}>",
        ["Query Sort By Expression"] = "List<Tuple{range: Uncertain}>",
        ["Aggregate"] = "Uncertain",
        ["Aggregate Starting"] = "Uncertain",
        ["Aggregate Plain"] = null,

        ["Own Add"] = null,
        ["Overloaded"] = null,
        ["Call Uncertain"] = "Uncertain",
        ["Call Plain"] = null,
        ["Call Overload Uncertain"] = "Uncertain",
        ["Call Overload Plain"] = null,

        ["Shared Definition"] = "Uncertain",
        ["Shared Plain Definition"] = null,
        ["Shared Call Uncertain"] = "Uncertain",
        ["Shared Call Plain"] = null,
        ["Shared Call Boolean"] = null,
        ["Shared Call Tuple"] = "Tuple{value: Uncertain}",
        ["Shared Call List"] = "Uncertain",
        ["Shared Call Own"] = "Uncertain",
        ["Shared Call Text"] = null,
    };

    #region Shapes of definitions

    [TestMethod]
    public void Shapes_OfReferenceTranslatorElm_AreFound() => AssertExpectedShapes(ReferenceElm());

    [TestMethod]
    public void Shapes_OfSdkTranslatedElm_AreFound() => AssertExpectedShapes(SdkElm());

    private static void AssertExpectedShapes(Library[] libraries)
    {
        var (library, shapes) = Analyze(libraries).Last();

        var found = library.statements.DistinctBy(statement => statement.name)
                           .ToDictionary(statement => statement.name, statement => shapes.ShapeOf(statement)?.ToString());
        found.Should().BeEquivalentTo(ExpectedShapes);
    }

    [TestMethod]
    [DataRow("Add One", "Uncertain")]
    [DataRow("Is Long", null)]
    [DataRow("Pair", "Tuple{value: Uncertain}")]
    [DataRow("First Of", "Uncertain")]
    public void Function_CalledWithAnUncertainty_HasItsOwnShape(string name, string? expected)
    {
        foreach (var libraries in new[] { ReferenceElm(), SdkElm() })
        {
            var (library, shapes) = Analyze(libraries).First();
            var function = library.statements.OfType<FunctionDef>().Single(f => f.name == name);

            LibraryUncertaintyShapes.IsLiftable(function).Should().BeTrue();
            shapes.ShapeOf(function).Should().BeNull();
            shapes.ShapeOf(function, lifted: true)?.ToString().Should().Be(expected);
        }
    }

    [TestMethod]
    [DataRow("Own Months", "Uncertain")]
    [DataRow("Text Length", null)]
    public void Function_WithoutAnOperandThatCanBeUncertain_HasOneShape(string name, string? expected)
    {
        var (library, shapes) = Analyze(ReferenceElm()).First();
        var function = library.statements.OfType<FunctionDef>().Single(f => f.name == name);

        LibraryUncertaintyShapes.IsLiftable(function).Should().BeFalse();
        shapes.ShapeOf(function)?.ToString().Should().Be(expected);
        shapes.ShapeOf(function, lifted: true).Should().BeNull();
    }

    [TestMethod]
    public void QueryClauses_HaveTheShapeOfTheirElement()
    {
        var (library, shapes) = Analyze(ReferenceElm()).Last();
        Query QueryOf(string name) => library.statements.Single(s => s.name == name).expression.Should().BeOfType<Query>().Subject;

        shapes.ShapeOf(QueryOf("Query of Uncertain").source[0]).Should().Be(UncertaintyShape.Uncertain);
        shapes.ShapeOf(QueryOf("Query Let").let[0]).Should().Be(UncertaintyShape.Uncertain);
        shapes.ShapeOf(QueryOf("Query Return").@return).Should().Be(UncertaintyShape.Uncertain);
        shapes.ShapeOf(QueryOf("Query With").relationship[0]).Should().Be(UncertaintyShape.Uncertain);
        shapes.ShapeOf(QueryOf("Query With").source[0]).Should().BeNull();
        shapes.ShapeOf(QueryOf("Aggregate").aggregate).Should().Be(UncertaintyShape.Uncertain, "the starting value 0 is plain, but the next one is not");
        var by = QueryOf("Query Sort By Expression").sort.by[0].Should().BeOfType<ByExpression>().Subject;
        shapes.ShapeOf(by.expression).Should().Be(UncertaintyShape.Uncertain);
    }

    [TestMethod]
    public void AgeOfThePatient_IsASource()
    {
        var library = Translate("""
            library AgeShapes version '1.0.0'
            using FHIR version '4.0.1'
            context Patient
            define "Age": AgeInYears()
            define "Age At": AgeInYearsAt(@2020)
            """).Single();

        var shapes = AnalyzeAlone(library);

        shapes.ShapeOf(library.statements.Single(s => s.name == "Age")).Should().Be(UncertaintyShape.Uncertain);
        shapes.ShapeOf(library.statements.Single(s => s.name == "Age At")).Should().Be(UncertaintyShape.Uncertain);
        shapes.ShapeOf(library.statements.Single(s => s.name == "Patient")).Should().BeNull();
    }

    [TestMethod]
    public void Definition_UsedBeforeItIsDefined_IsFollowed()
    {
        ExpressionDef Define(string name, Expression expression) => new() { name = name, expression = expression };
        var library = LibraryOf(
            Define("A", new ExpressionRef { name = "B" }),
            Define("B", new ExpressionRef { name = "C" }),
            Define("C", new DurationBetween()));

        var shapes = AnalyzeAlone(library);

        shapes.ShapeOf(library.statements[0]).Should().Be(UncertaintyShape.Uncertain);
        shapes.ShapeOf(library.statements[0].expression).Should().Be(UncertaintyShape.Uncertain);
    }

    [TestMethod]
    public void Function_ThatNestsItsOwnResultWithoutEnd_EndsWithAnyShape()
    {
        var library = LibraryOf(new FunctionDef
        {
            name = "Nest",
            operand = [],
            expression = new List { element = [new DurationBetween(), new FunctionRef { name = "Nest", operand = [] }] },
        });

        AnalyzeAlone(library).ShapeOf(library.statements[0]).Should().NotBeNull();
    }

    [TestMethod]
    public void References_ThatDoNotResolve_HaveNoShape()
    {
        Expression[] references =
        [
            new ExpressionRef { name = "Missing" },
            new ExpressionRef { name = "Missing", libraryName = "Missing" },
            new FunctionRef { name = "Missing", operand = [new DurationBetween()] },
            new FunctionRef { name = "Missing", libraryName = "Missing" },
            new OperandRef { name = "Missing" },
            new AliasRef { name = "Missing" },
            new QueryLetRef { name = "Missing" },
            new IdentifierRef { name = "Missing" },
            new Property { path = "missing", scope = "Missing" },
            new Property(),
            new Query(),
            new If(),
            new Add(),
        ];
        var library = LibraryOf(references.Select((reference, i) => new ExpressionDef { name = $"D{i}", expression = reference }).ToArray());

        var shapes = AnalyzeAlone(library);

        library.statements.Select(statement => shapes.ShapeOf(statement)).Should().AllSatisfy(shape => shape.Should().BeNull());
    }

    #endregion

    #region Switch

    [TestMethod]
    public void ByDefault_NoValueIsUncertain()
    {
        foreach (var libraries in new[] { ReferenceElm(), SdkElm() })
            Analyze(libraries, CodeBuilderSettings.Default).Should().AllSatisfy(result => result.shapes.IsEmpty.Should().BeTrue());
    }

    #endregion

    #region Operator table

    private static IEnumerable<Type> OperatorTypes =>
        typeof(Expression).Assembly.GetTypes()
            .Where(type => type is { IsAbstract: false, IsPublic: true } && type.IsAssignableTo(typeof(Expression)));

    [TestMethod]
    public void EveryElmOperator_HasARule_ForEachOfItsOperands()
    {
        UncertaintyOperators.All.Keys.Should().BeEquivalentTo(OperatorTypes);

        foreach (var (type, rule) in UncertaintyOperators.All)
        {
            var paths = rule.Operands.Select(operand => operand.Path.Split('[')[0]).Distinct();
            paths.Should().BeEquivalentTo(OperandSlots(type).Select(slot => slot.path).Distinct(), "{0} has these operands", type.Name);
        }
    }

    [TestMethod]
    public void EveryOperand_OfEveryElmOperator_IsVisited()
    {
        foreach (var type in OperatorTypes)
        {
            var operands = new List<Expression>();
            var expression = (Expression)CreateWithOperands(type, operands);
            var library = LibraryOf(new ExpressionDef { name = "D", expression = expression });

            var shapes = AnalyzeAlone(library);

            var rule = UncertaintyOperators.RuleFor(expression)!;
            rule.Operands.SelectMany(operand => operand.Read(expression)).Where(operand => operand is DurationBetween).ToHashSet()
                .SetEquals(operands).Should().BeTrue("the rule of {0} reads each of its operands", type.Name);
            foreach (var operand in operands)
                shapes.ShapeOf(operand).Should().Be(UncertaintyShape.Uncertain, "each operand of {0} is visited", type.Name);
        }
    }

    [TestMethod]
    public void NoOperatorThatTheCompilerDoesNotTranslate_IsAnOperatorMethod()
    {
        var methods = typeof(ICqlOperators).GetMethods().Select(method => method.Name).ToHashSet();

        UncertaintyOperators.All.Where(entry => entry.Value.Result is ResultRule.NotTranslated && entry.Key != typeof(Aggregate))
                            .Select(entry => entry.Key.Name)
                            .Should().NotContain(name => methods.Contains(name), "Aggregate is the method of a query's aggregate clause only");
    }

    [TestMethod]
    public void OperandWithAMeaningForNull_IsToldFromTheOthers()
    {
        UncertaintyOperators.RuleFor(new Substring())!.UseOf(nameof(Substring.stringToSub)).Should().Be(OperandUse.OneValue);
        UncertaintyOperators.RuleFor(new Substring())!.UseOf(nameof(Substring.length)).Should().Be(OperandUse.NullResult);
        UncertaintyOperators.RuleFor(new Hl7.Cql.Elm.Interval())!.UseOf("high").Should().Be(OperandUse.NullResult);
        UncertaintyOperators.RuleFor(new LowBoundary())!.UseOf("operand[1]").Should().Be(OperandUse.NullResult);
        UncertaintyOperators.RuleFor(new Avg())!.UseOf("source").Should().Be(OperandUse.EveryValue);
    }

    /// <summary>The properties of an operator that hold an operand, with the path to them through its clauses.</summary>
    private static IEnumerable<(string path, PropertyInfo property)> OperandSlots(Type type, string prefix = "")
    {
        foreach (var property in type.GetProperties().Where(property => property.CanWrite))
        {
            var valueType = property.PropertyType.IsArray ? property.PropertyType.GetElementType()! : property.PropertyType;
            if (valueType.IsAssignableTo(typeof(Expression)))
            {
                yield return (prefix + property.Name, property);
            }
            else if (IsClause(valueType))
            {
                foreach (var clause in ConcreteTypes(valueType))
                {
                    foreach (var slot in OperandSlots(clause, $"{prefix}{property.Name}."))
                        yield return slot;
                }
            }
        }
    }

    /// <summary>Whether the type is a part of an ELM operator that can hold operands but is not one itself.</summary>
    private static bool IsClause(Type type) =>
        type.IsClass && type.Namespace == typeof(Element).Namespace
        && !type.IsAssignableTo(typeof(Expression)) && !type.IsAssignableTo(typeof(TypeSpecifier)) && !type.IsAssignableTo(typeof(CqlToElmBase));

    private static IEnumerable<Type> ConcreteTypes(Type type) =>
        type.IsAbstract
            ? type.Assembly.GetTypes().Where(candidate => !candidate.IsAbstract && candidate.IsAssignableTo(type))
            : [type];

    /// <summary>Creates an element with a duration as every operand, and adds those to <paramref name="operands"/>.</summary>
    private static object CreateWithOperands(Type type, List<Expression> operands)
    {
        var element = Activator.CreateInstance(type)!;
        foreach (var property in type.GetProperties().Where(property => property.CanWrite))
        {
            var isArray = property.PropertyType.IsArray;
            var valueType = isArray ? property.PropertyType.GetElementType()! : property.PropertyType;
            object[] values;
            if (valueType == typeof(Expression))
            {
                values = Enumerable.Range(0, isArray ? 2 : 1).Select(_ => (object)new DurationBetween()).ToArray();
                operands.AddRange(values.Cast<Expression>());
            }
            else if (!IsClause(valueType))
            {
                continue;
            }
            else
            {
                values = ConcreteTypes(valueType).Select(clause => CreateWithOperands(clause, operands)).ToArray();
            }

            if (isArray)
            {
                var array = Array.CreateInstance(valueType, values.Length);
                values.CopyTo(array, 0);
                property.SetValue(element, array);
            }
            else
            {
                property.SetValue(element, values[0]);
            }
        }

        return element;
    }

    #endregion

    #region Shapes

    private static readonly UncertaintyShape Uncertain = UncertaintyShape.Uncertain;
    private static readonly UncertaintyShape Any = UncertaintyShape.Any;

    [TestMethod]
    public void Join_IsTheSameInBothOrders()
    {
        var list = UncertaintyShape.ListOf(Uncertain);
        var tupleA = UncertaintyShape.TupleOf([("a", Uncertain), ("n", null)]);
        var tupleB = UncertaintyShape.TupleOf([("b", list)]);
        (UncertaintyShape? left, UncertaintyShape? right, string? joined)[] cases =
        [
            (null, null, null),
            (Uncertain, null, "Uncertain"),
            (Uncertain, Uncertain, "Uncertain"),
            (Uncertain, list, "Any"),
            (list, Any, "Any"),
            (tupleA, tupleB, "Tuple{a: Uncertain, b: List<Uncertain>}"),
            (UncertaintyShape.ListOf(tupleA), UncertaintyShape.ListOf(tupleB), "List<Tuple{a: Uncertain, b: List<Uncertain>}>"),
        ];

        foreach (var (left, right, joined) in cases)
        {
            UncertaintyShape.Join(left, right)?.ToString().Should().Be(joined);
            UncertaintyShape.Join(right, left).Should().Be(UncertaintyShape.Join(left, right));
        }
    }

    [TestMethod]
    public void Conform_KeepsWhatTheTypeAllows()
    {
        var tupleType = new TupleTypeSpecifier
        {
            element =
            [
                new TupleElementDefinition { name = "a", elementType = SystemTypes.IntegerType },
                new TupleElementDefinition { name = "s", elementType = SystemTypes.StringType },
            ],
        };
        var choice = new ChoiceTypeSpecifier { choice = [SystemTypes.IntegerType, SystemTypes.StringType] };
        var otherChoice = new ChoiceTypeSpecifier { choice = [SystemTypes.CodeType, SystemTypes.StringType] };
        (UncertaintyShape? shape, TypeSpecifier? type, string? conformed)[] cases =
        [
            (null, SystemTypes.IntegerType, null),
            (Uncertain, null, "Uncertain"),
            (Uncertain, SystemTypes.IntegerType, "Uncertain"),
            (Uncertain, SystemTypes.DecimalType, null),
            (Uncertain, SystemTypes.AnyType, "Any"),
            (Uncertain, choice, "Any"),
            (Any, SystemTypes.IntegerType, "Uncertain"),
            (Any, otherChoice, null),
            (Any, tupleType, "Tuple{a: Uncertain}"),
            (Any, tupleType.ToListType(), "List<Tuple{a: Uncertain}>"),
            (Any, SystemTypes.IntegerType.ToIntervalType(), null),
            (UncertaintyShape.ListOf(Uncertain), SystemTypes.IntegerType.ToListType(), "List<Uncertain>"),
            (UncertaintyShape.ListOf(Uncertain), SystemTypes.StringType.ToListType(), null),
            (UncertaintyShape.TupleOf([("a", Uncertain), ("b", Uncertain)]), tupleType, "Tuple{a: Uncertain}"),
        ];

        foreach (var (shape, type, conformed) in cases)
            UncertaintyShape.Conform(shape, type)?.ToString().Should().Be(conformed, "{0} as {1}", shape, type);
    }

    [TestMethod]
    public void ReadPath_FollowsElementsAndIndexes()
    {
        var tuple = UncertaintyShape.TupleOf(
        [
            ("a", Uncertain),
            ("list", UncertaintyShape.ListOf(Uncertain)),
            ("nested", UncertaintyShape.TupleOf([("a", Uncertain)])),
        ]);
        (UncertaintyShape? source, string path, string? read)[] cases =
        [
            (tuple, "a", "Uncertain"),
            (tuple, "missing", null),
            (tuple, "nested.a", "Uncertain"),
            (tuple, "nested.missing", null),
            (tuple, "list[0]", "Uncertain"),
            (UncertaintyShape.ListOf(tuple), "a", "List<Uncertain>"),
            (Uncertain, "a", null),
            (Any, "a", "Any"),
            (null, "a", null),
        ];

        foreach (var (source, path, read) in cases)
            UncertaintyShape.ReadPath(source, path)?.ToString().Should().Be(read, "{0} of {1}", path, source);
    }

    #endregion

    private static Library[] ReferenceElm() =>
        FixtureLibraries.Select(name => Library.LoadFromJson(new FileInfo(FixturePath(name, "json")))!).ToArray();

    private static Library[] SdkElm() => Translate(FixtureLibraries.Select(name => File.ReadAllText(FixturePath(name, "cql"))).ToArray());

    private static string FixturePath(string name, string extension) => Path.Combine("Input", "ELM", "Test", $"{name}.{extension}");

    private static Library[] Translate(params string[] cql)
    {
        var libraries = new CqlToolkit()
            .AddCqlLibraries(cql.Select(source => CqlLibraryString.Parse(source)))
            .TranslateToElm()
            .GetCqlToolkitResults()
            .Select(result => result.elmLibrary)
            .ToArray();
        libraries.SelectMany(library => library.GetErrors()).Should().BeEmpty();
        return libraries;
    }

    /// <summary>Compiles the libraries, and gives the shapes that the compiler found, in the order of the libraries.</summary>
    private static (Library library, LibraryUncertaintyShapes shapes)[] Analyze(Library[] libraries, CodeBuilderSettings? settings = null)
    {
        using var serviceProvider = ElmToolkitServices
            .AddCqlCompilerServices(
                new ServiceCollection().AddDebugLogging(),
                settings ?? new CodeBuilderSettings { UncertainIntegers = true })
            .BuildServiceProvider(validateScopes: true);
        using var scope = serviceProvider.CreateScope();

        var context = new LibrarySetCodeBuilderContext(
            scope.ServiceProvider.GetRequiredService<LibraryCodeBuilder>(),
            scope.ServiceProvider.GetRequiredService<LibraryPreprocessorBuilder>(),
            new LibrarySet("", libraries),
            new CqlDefinitionDictionary());
        context.BuildEachLibraryDefinitions().Count().Should().Be(libraries.Length);

        return libraries.Select(library => (library, context.UncertaintyShapes[library.VersionedLibraryIdentifier]))
                        .OrderBy(result => Array.IndexOf(FixtureLibraries, result.library.VersionedLibraryIdentifier))
                        .ToArray();
    }

    private static LibraryUncertaintyShapes AnalyzeAlone(Library library) =>
        UncertaintyAnalyzer.Analyze(library, _ => null, UncertaintySources.Calculations);

    private static Library LibraryOf(params ExpressionDef[] statements) =>
        new() { identifier = new VersionedIdentifier { id = "Shapes", version = "1.0.0" }, statements = statements };
}
