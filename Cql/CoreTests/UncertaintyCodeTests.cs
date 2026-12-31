/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using Hl7.Cql.CodeGeneration.NET;
using Hl7.Cql.CodeGeneration.NET.Toolkit;
using Hl7.Cql.CodeGeneration.NET.Toolkit.Internal;
using Hl7.Cql.Compiler;
using Hl7.Cql.Compiler.CodeModel;
using Hl7.Cql.Compiler.Preprocessing;
using Hl7.Cql.CqlToElm;
using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.CqlToElm.Toolkit.Extensions;
using Hl7.Cql.Elm;
using Hl7.Cql.Exceptions;
using Hl7.Cql.Fhir;
using Hl7.Cql.Invocation.Toolkit;
using Hl7.Cql.Invocation.Toolkit.Extensions;
using Hl7.Cql.Primitives;
using Hl7.Cql.Runtime;
using Hl7.Cql.Runtime.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoreTests;

/// <summary>
/// The generated code for values that can be an uncertainty, compiled and run. In the fixture, <c>"Wide"</c> is the
/// uncertainty from 16 to 44 in a value of a choice type, <c>"Exact"</c> is 5 and <c>"Text"</c> is a String.
/// </summary>
[TestClass]
public class UncertaintyCodeTests
{
    private static readonly string[] FixtureLibraries = ["UncertaintyCodeSharedTest-1.0.0", "UncertaintyCodeTest-1.0.0"];

    /// <summary>
    /// What each definition of the fixture gives when <c>"W"</c> is the uncertainty from 16 to 44 and <c>"E"</c> is 5.
    /// </summary>
    private static readonly (string Definition, string Expected)[] Expected =
    [
        ("Forward", "uncertainty[17, 45]"),
        ("W", "uncertainty[16, 44]"),
        ("E", "5"),
        ("L", "{uncertainty[16, 44], 5, null}"),
        ("Add", "uncertainty[17, 45]"),
        ("Subtract", "uncertainty[56, 84]"),
        ("Multiply", "uncertainty[32, 88]"),
        ("Truncated Divide", "uncertainty[4, 11]"),
        ("Truncated Divide By Wide", "null"),
        ("Negate", "uncertainty[-44, -16]"),
        ("Abs", "uncertainty[0, 24]"),
        ("Sum", "uncertainty[19, 47]"),
        ("Modulo", "null"),
        ("Modulo Exact", "2"),
        ("Divide", "null"),
        ("Divide Exact", "2.5"),
        ("Power", "null"),
        ("Power Exact", "25"),
        ("Log", "null"),
        ("Ln", "null"),
        ("Exp", "null"),
        ("Successor", "null"),
        ("Successor Exact", "6"),
        ("Predecessor Exact", "4"),
        ("Ceiling", "null"),
        ("Ceiling Exact", "5"),
        ("Floor Exact", "5"),
        ("Truncate Exact", "5"),
        ("Round", "null"),
        ("Round Exact", "1.23457"),
        ("Round Operand", "null"),
        ("Low Boundary", "null"),
        ("Low Boundary Exact", "1.58700"),
        ("Greater", "True"),
        ("Greater Unknown", "null"),
        ("Greater False", "False"),
        ("Greater Or Equal", "True"),
        ("Less", "False"),
        ("Less Or Equal", "True"),
        ("Greater Decimal", "null"),
        ("Equal", "null"),
        ("Equal False", "False"),
        ("Equal Exact", "True"),
        ("Not Equal", "null"),
        ("Not Equal True", "True"),
        ("Equivalent", "False"),
        ("Equivalent Exact", "True"),
        ("Between", "True"),
        ("Between Unknown", "null"),
        ("Lists Equal", "True"),
        ("Lists Equal Wide", "null"),
        ("Lists Equivalent", "True"),
        ("Lists Equivalent Wide", "False"),
        ("Tuples Equal", "True"),
        ("Tuples Equal Wide", "null"),
        ("In Interval", "True"),
        ("In Interval Unknown", "null"),
        ("Interval Contains", "True"),
        ("Interval Includes", "null"),
        ("Included In Interval", "False"),
        ("Properly In Interval", "null"),
        ("Properly In Interval Exact", "True"),
        ("In List", "False"),
        ("In List Exact", "True"),
        ("List Contains", "True"),
        ("List Contains Wide", "True"),
        ("List Includes", "True"),
        ("List Included In", "True"),
        ("List Includes Element", "True"),
        ("List Properly Includes", "True"),
        ("List Properly Included In", "True"),
        ("List Properly Contains", "True"),
        ("Is Null", "False"),
        ("Is Not Null", "True"),
        ("Coalesce", "uncertainty[16, 44]"),
        ("Coalesce Plain First", "1"),
        ("Coalesce List", "uncertainty[16, 44]"),
        ("Is Integer", "True"),
        ("Is String", "False"),
        ("Is Interval", "False"),
        ("Choice Is Integer", "True"),
        ("Choice Is String", "False"),
        ("Text Is Integer", "False"),
        ("Choice As String", "null"),
        ("Text As Integer", "null"),
        ("Cast Wide", "uncertainty[16, 44]"),
        ("Cast Exact", "5"),
        ("Cast Text", "InvalidCastException"),
        ("Cast Wide As String", "InvalidCastException"),
        ("If Then", "uncertainty[16, 44]"),
        ("If Else", "1"),
        ("If Null", "null"),
        ("Case", "uncertainty[16, 44]"),
        ("Case Comparand", "'other'"),
        ("Case Comparand Exact", "'five'"),
        ("Case Of Type", "uncertainty[16, 44]"),
        ("If Of Type", "uncertainty[17, 45]"),
        ("Choice", "uncertainty[16, 44]"),
        ("Choice Round Trip", "uncertainty[17, 45]"),
        ("Choice Exact", "5"),
        ("Choice Of List", "{uncertainty[16, 44], 1}"),
        ("Choice Of List Is List", "True"),
        ("Choice Of List As List", "{uncertainty[16, 44], 1}"),
        ("Choice Of Tuple", "(uncertainty[16, 44], 'x')"),
        ("Choice Of Tuple As Tuple", "uncertainty[16, 44]"),
        ("Choice List", "{uncertainty[16, 44], 'x', 3}"),
        ("Choice List Integers", "{uncertainty[16, 44], 3}"),
        ("To Decimal", "null"),
        ("To Decimal Exact", "5"),
        ("To Long", "null"),
        ("To Quantity", "null"),
        ("To Quantity Exact", "5 '1'"),
        ("To String", "null"),
        ("To String Exact", "'5'"),
        ("To Boolean", "null"),
        ("Converts To String", "null"),
        ("Concatenate", "'days: '"),
        ("Substring", "null"),
        ("Substring Exact", "'bcdef'"),
        ("Date", "null"),
        ("Date Exact", "2014-05-01"),
        ("Time", "null"),
        ("Time Exact", "05:01"),
        ("DateTime", "null"),
        ("DateTime Exact", "2014-01-01T05Z"),
        ("Interval", "null"),
        ("Interval Exact", "[5, 100]"),
        ("Interval Of Decimal", "null"),
        ("Interval Of Decimal Exact", "[5, 100.0]"),
        ("Slice", "null"),
        ("Slice Exact", "{1, 2, 3, 4, 5}"),
        ("First", "uncertainty[16, 44]"),
        ("Last", "uncertainty[16, 44]"),
        ("Indexer", "5"),
        ("Indexer Wide", "null"),
        ("Index Of", "1"),
        ("Exists", "True"),
        ("Count", "2"),
        ("Distinct", "{5, uncertainty[16, 44], uncertainty[16, 44]}"),
        ("Flatten", "{uncertainty[16, 44], 1}"),
        ("Singleton", "uncertainty[16, 44]"),
        ("Union", "{uncertainty[16, 44], 1}"),
        ("Intersect", "{5}"),
        ("Except", "{1}"),
        ("Tail", "{uncertainty[16, 44]}"),
        ("Min", "1"),
        ("Min Undetermined", "null"),
        ("Max", "100"),
        ("Avg", "null"),
        ("Avg Exact", "3"),
        ("Median", "null"),
        ("Median Exact", "2"),
        ("Mode", "null"),
        ("Mode Exact", "5"),
        ("Product", "null"),
        ("Product Exact", "10"),
        ("StdDev", "null"),
        ("PopulationStdDev", "null"),
        ("Variance", "null"),
        ("PopulationVariance", "null"),
        ("Geometric Mean", "null"),
        ("Tuple", "(uncertainty[16, 44], 1, (uncertainty[16, 44]))"),
        ("Tuple Element", "uncertainty[16, 44]"),
        ("Tuple Nested Element", "uncertainty[16, 44]"),
        ("Tuple Null Element", "null"),
        ("Query Where", "{uncertainty[16, 44]}"),
        ("Query Return", "{uncertainty[17, 45], uncertainty[18, 46]}"),
        ("Query Return Plain", "{True, False, null}"),
        ("Query Let", "{uncertainty[16, 44], uncertainty[32, 88]}"),
        ("Query Two Sources", "{uncertainty[17, 45], uncertainty[18, 46]}"),
        ("Query Two Sources Tuple", "{(1, uncertainty[16, 44])}"),
        ("Query With", "{5}"),
        ("Query Singleton", "uncertainty[17, 45]"),
        ("Query Sort", "{5, 15}"),
        ("Query Sort By Element", "{(5, 1), (15, 3)}"),
        ("Query Sort By Expression", "{(15, 3), (5, 1)}"),
        ("Query Average", "null"),
        ("Aggregate", "uncertainty[35, 91]"),
        ("Aggregate Starting", "uncertainty[19, 47]"),
        ("Message", "uncertainty[16, 44]"),
        ("Cast Choice Of List", "{uncertainty[16, 44], 1}"),
        ("Plain Choice Of List", "{1, 2}"),
        ("Cast Plain Choice Of List", "{1, 2}"),
        ("Cast Choice Of Tuple", "uncertainty[16, 44]"),
        ("Cast Text As List", "InvalidCastException"),
        ("Choice Of List Is List Of Any", "True"),
        ("Choice Of List Is String", "False"),
        ("Choice Of Tuples", "(uncertainty[16, 44])"),
        ("Choice Of Tuples Element", "uncertainty[16, 44]"),
        ("Null Choice As Integer", "null"),
        ("List Of Any", "{uncertainty[16, 44], 'x'}"),
        ("If List", "{1}"),
        ("If Tuple", "(1)"),
        ("Coalesce Tuple", "(1)"),
        ("Union Of Tuples", "{(1), (uncertainty[16, 44])}"),
        ("Tuple In List", "True"),
        ("Tuples Equivalent", "True"),
        ("List In List", "True"),
        ("Lists Of Lists Equal", "True"),
        ("Indexer Exact", "6"),
        ("Quantity Value", "5"),
        ("Quantity Value Wide", "null"),
        ("Sort Wide", "{50, uncertainty[16, 44], 1}"),
        ("Without", "{6}"),
        ("Mode Of Tuples", "(5)"),
        ("Query Of Choices", "{True, False}"),
        ("Implies", "null"),
        ("To Concatenated Text", "'n = 5'"),
        ("Between Wide", "null"),
        ("Tuple Sum", "uncertainty[17, 45]"),
        ("Call Wide", "uncertainty[17, 45]"),
        ("Call Plain", "3"),
        ("Call Null", "null"),
        ("Call Null Test", "True"),
        ("Call Overload Wide", "uncertainty[32, 88]"),
        ("Call Overload Text", "3"),
        ("Call Of Choice", "uncertainty[17, 45]"),
        ("Call Of Choice Plain", "0"),
        ("Call Of Tuple", "uncertainty[19, 47]"),
        ("Call Shared Definition", "uncertainty[17, 45]"),
        ("Call Shared Wide", "uncertainty[17, 45]"),
        ("Call Shared Plain", "2"),
        ("Call Shared Boolean", "null"),
        ("Call Shared List", "uncertainty[16, 44]"),
        ("Call Shared Tuple", "uncertainty[16, 44]"),
        ("Call Shared Own", "uncertainty[32, 88]"),
        ("Duration", "31"),
        ("Duration In Range", "True"),
        ("Duration In Interval", "[31, 40]"),
        ("Duration Of Dates", "uncertainty[0, 11]"),
        ("Duration Of DateTimes", "uncertainty[8, 9]"),
        ("Duration Of Date And DateTime", "uncertainty[16, 17]"),
        ("Duration Of Times", "uncertainty[0, 1]"),
        ("Duration In Weeks", "uncertainty[2, 6]"),
        ("Difference Of Dates", "uncertainty[7, 18]"),
        ("Difference Of DateTimes", "uncertainty[3, 26]"),
        ("Difference Of Times", "uncertainty[146, 205]"),
        ("Difference Exact", "9"),
        ("Seconds", "1"),
        ("Milliseconds", "uncertainty[501, 1500]"),
        ("Duration Of Null", "null"),
        ("Age At Of Dates", "uncertainty[17, 18]"),
        ("Age At Of Dates Exact", "18"),
        ("Age At On Birthday", "uncertainty[17, 18]"),
        ("Age At On Birthday Is Adult", "null"),
        ("Age At On Birthday Is Adult By Date", "True"),
        ("Age At After Birthday", "18"),
        ("Age Of Date", "uncertainty[17, 18]"),
        ("Age Of DateTime", "1"),
        ("Age On Birthday", "uncertainty[17, 18]"),
        ("Not Uncertain", "3"),
        ("Avg Of Definition", "null"),
        ("Avg Of Definition Exact", "5.5"),
        ("Avg Of Filtered", "null"),
        ("Avg Of Division", "null"),
        ("Avg Of Division Exact", "3.0"),
        ("Avg Of Let", "null"),
        ("Avg Of Tuple Element", "null"),
        ("Avg Of Two Sources", "null"),
        ("Avg Of Function", "null"),
        ("Avg Of Function Exact", "2.0"),
        ("Sum Of Mixed", "null"),
        ("Sum Of Mixed Exact", "7.5"),
        ("Sum Of Modulo", "null"),
        ("Sum Of Quotient", "uncertainty[102, 108]"),
        ("Sum Of Undetermined", "null"),
        ("Max Of Converted", "null"),
        ("Median Of Mixed", "null"),
        ("Count Of Converted", "null"),
        ("Count Of Converted Exact", "2"),
        ("Count Of Null", "0"),
        ("Exists Converted", "null"),
        ("Exists Converted Exact", "True"),
        ("Mode Of Tuples Wide", "null"),
        ("Mode Of Lists", "null"),
        ("Mode Of Lists Exact", "{5}"),
        ("Mode Of Choices", "null"),
        ("Mode Of Choices Exact", "'x'"),
        ("Combine", "null"),
        ("Combine Exact", "'5x'"),
        ("Avg Of Division With Null", "3.0"),
        ("Avg Of If", "2.5"),
        ("Max Of Last Of None", "1.0"),
        ("Max Of Last", "null"),
    ];

    public static IEnumerable<object[]> Definitions() => Expected.Select(row => new object[] { row.Definition, row.Expected });

    private static readonly Lazy<Compiled> Sdk = new(() => Compile(Translate(FixtureLibraries.Select(name => File.ReadAllText(FixturePath(name, "cql"))).ToArray())));

    private static readonly Lazy<Compiled> Reference = new(
        () => Compile(FixtureLibraries.Select(name => Library.LoadFromJson(new FileInfo(FixturePath(name, "json")))!).ToArray()));

    [ClassCleanup]
    public static void Cleanup()
    {
        Sdk.Value.Dispose();
        Reference.Value.Dispose();
    }

    [TestMethod]
    [DynamicData(nameof(Definitions))]
    public void SdkTranslator(string definition, string expected) => Sdk.Value.Evaluate(definition).Should().Be(expected);

    [TestMethod]
    [DynamicData(nameof(Definitions))]
    public void ReferenceTranslator(string definition, string expected) => Reference.Value.Evaluate(definition).Should().Be(expected);

    [TestMethod]
    public void LiftedFunction_IsNoDefinitionOfTheLibrary()
    {
        Sdk.Value.CSharp["UncertaintyCodeTest"].Should().Contain("public CqlUncertain<int>? Own_Add__Uncertain(CqlContext context, CqlUncertain<int>? a, CqlUncertain<int>? b)");

        var definitions = Sdk.Value.Library("UncertaintyCodeTest").Definitions;
        definitions.Keys.Should().NotContain(signature => signature.Name.Contains("__Uncertain"));
        definitions.Keys.Where(signature => signature.Name == "Own Add").Should().ContainSingle()
                   .Which.Should().Be(new DefinitionSignature("Own Add", [typeof(int?), typeof(int?)]));
    }

    [TestMethod]
    public void LiftedFunction_HasNameOfNoOtherDefinition()
    {
        using var compiled = Compile(Translate(
            """
            library LiftedNames version '1.0.0'
            define "Wide": if 1 = 1 then days between DateTime(2014, 1, 15) and DateTime(2014, 2) else 'none'
            define "Add One__Uncertain": 1
            define "Add_One__Uncertain_": 2
            define function "Add One"(value Integer): value + 1
            """,
            """
            library LiftedNamesCaller version '1.0.0'
            include LiftedNames version '1.0.0' called Names
            define "Wide": if 1 = 1 then days between DateTime(2014, 1, 15) and DateTime(2014, 2) else 'none'
            define "Call": Names."Add One"("Wide" as Integer)
            """));

        compiled.CSharp["LiftedNames"].Should().Contain("CqlUncertain<int>? Add_One__Uncertain__(CqlContext context");
        compiled.Evaluate("Call").Should().Be("uncertainty[17, 45]");
    }

    /// <summary>No translator accepts a function that calls itself, but the ELM can have one.</summary>
    [TestMethod]
    public void RecursiveFunction_CallsItsLiftedVariant()
    {
        var libraries = Translate(
            """
            library Recursive version '1.0.0'
            define "Wide": if 1 = 1 then days between DateTime(2014, 1, 15) and DateTime(2014, 2) else 'none'
            define function "Other"(n Integer): n
            define function "Down"(n Integer): if n <= 0 then n else "Other"(n - 50)
            define "Call Wide": "Down"("Wide" as Integer)
            define "Call Plain": "Down"(120)
            """);
        var body = libraries[0].statements.OfType<FunctionDef>().Single(function => function.name == "Down").expression.Should().BeOfType<If>().Subject;
        body.@else.Should().BeOfType<FunctionRef>().Subject.name = "Down";

        using var compiled = Compile(libraries);

        compiled.CSharp["Recursive"].Should().Contain("this.Down__Uncertain(context, ").And.Contain("this.Down(context, ");
        compiled.Evaluate("Call Wide").Should().Be("uncertainty[-34, -6]");
        compiled.Evaluate("Call Plain").Should().Be("-30");
    }

    [TestMethod]
    public void LiftedFunction_ExistsWhenItsBodyIgnoresTheOperand()
    {
        using var compiled = Compile(Translate(
            """
            library Constant version '1.0.0'
            define function "Always"(value Integer): 7
            """,
            """
            library ConstantCaller version '1.0.0'
            include Constant version '1.0.0' called Constant
            define "Wide": if 1 = 1 then days between DateTime(2014, 1, 15) and DateTime(2014, 2) else 'none'
            define "Call": Constant."Always"("Wide" as Integer)
            """));

        compiled.Evaluate("Call").Should().Be("7");
    }

    [TestMethod]
    public void TypeTestOfCoalesce_Compiles()
    {
        using var compiled = Compile(Translate(
            """
            library TypeTests version '1.0.0'
            define "Wide": if 1 = 1 then days between DateTime(2014, 1, 15) and DateTime(2014, 2) else 'none'
            define "Text": if 1 = 2 then days between @2014-01-01 and @2014-01-06 else 'abc'
            define "Integer": Coalesce("Wide", "Text") is Integer
            define "String": Coalesce("Wide", "Text") is String
            """));

        compiled.Evaluate("Integer").Should().Be("True");
        compiled.Evaluate("String").Should().Be("False");
    }

    /// <summary>The same wide range twice is not known to be the same value, also as an element of a tuple or a list.</summary>
    [TestMethod]
    [Ignore("https://github.com/FirelyTeam/firely-cql-sdk/issues/2422")]
    [DataRow("Tuples")]
    [DataRow("Lists")]
    public void EqualWideElements_AreNotKnownToBeEqual(string definition)
    {
        using var compiled = Compile(Translate(
            """
            library EqualWideElements version '1.0.0'
            define "U": days between DateTime(2014, 1, 15) and DateTime(2014, 2)
            define "V": days between DateTime(2014, 1, 15) and DateTime(2014, 2)
            define "Tuples": Tuple { a: "U" } = Tuple { a: "V" }
            define "Lists": { "U" + 0 } = { "U" + 0 }
            """));

        compiled.Evaluate(definition).Should().Be("null");
    }

    /// <summary>
    /// An operator that needs one value has none in a list with an uncertainty, also when the type of the operand does
    /// not tell that it is a list. No translator passes such an operand without a cast, but the ELM can have one.
    /// </summary>
    [TestMethod]
    [DataRow("Wide List")]
    [DataRow("Wide Tuple")]
    [DataRow("Nested")]
    [DataRow("Wide Number")]
    public void OpenOperandWithUncertaintyInIt_IsNullForOneValue(string definition)
    {
        var libraries = Translate(
            """
            library OpenOperands version '1.0.0'
            define "Wide": if 1 = 1 then days between DateTime(2014, 1, 15) and DateTime(2014, 2) else 'none'
            define "Text": if 1 = 2 then days between @2014-01-01 and @2014-01-06 else 'abc'
            define "Wide List": { "Wide" as Integer, 1 } as Any
            define "Wide Tuple": Tuple { a: "Wide" as Integer } as Any
            define "Nested": { Tuple { a: { "Wide" as Integer } } } as Any
            define "Wide Number": ("Wide" as Integer) as Any
            define "Abc": "Text" as Any
            define "Wide Text": 'text'
            define "Exact Text": 'text'
            """);
        setOperand("Wide Text", definition);
        setOperand("Exact Text", "Abc");

        using var compiled = Compile(libraries);

        compiled.Evaluate("Wide Text").Should().Be("null");
        compiled.Evaluate("Exact Text").Should().Be("'abc'");

        void setOperand(string name, string operand) =>
            libraries[0].statements.Single(statement => statement.name == name).expression = new Hl7.Cql.Elm.ToString
            {
                operand = new ExpressionRef { name = operand, resultTypeName = SystemTypes.AnyType.name },
                resultTypeName = SystemTypes.StringType.name,
            };
    }

    /// <summary>
    /// The shapes decide the types in the generated code, so an uncertainty where they have none is not passed on.
    /// </summary>
    [TestMethod]
    public void UncertaintyWithoutShape_IsABuildError()
    {
        using var serviceProvider = ElmToolkitServices
            .AddCqlCompilerServices(new ServiceCollection().AddDebugLogging())
            .BuildServiceProvider(validateScopes: true);
        using var scope = serviceProvider.CreateScope();
        var library = new Library { identifier = new VersionedIdentifier { id = "Shapes", version = "1.0.0" } };
        var libraryContext = new LibraryCodeBuilderContext(
            NullLogger<LibraryCodeBuilder>.Instance,
            scope.ServiceProvider.GetRequiredService<CodeBuilder>(),
            scope.ServiceProvider.GetRequiredService<LibraryPreprocessorBuilder>(),
            library,
            new CqlDefinitionDictionary());
        var context = scope.ServiceProvider.GetRequiredService<CodeBuilder>().NewCodeBuilderContext(
            libraryContext,
            new Dictionary<string, CodeLocal> { ["days"] = new(typeof(CqlUncertain<int>?), "days") });

        var translate = () => context.TranslateArg(new OperandRef { name = "days", resultTypeSpecifier = SystemTypes.IntegerType });

        translate.Should().Throw<CqlException>().WithMessage("*The value is an uncertainty (CqlUncertain<int>?), but OperandRef is not known to give one here.*");
    }

    private static string Format(object? value) =>
        value switch
        {
            null                                             => "null",
            string text                                      => $"'{text}'",
            CqlTupleMetadata                                 => "",
            ITuple tuple                                     => $"({string.Join(", ", Enumerable.Range(1, tuple.Length - 1).Select(i => Format(tuple[i])))})",
            IFormattable number and (int or long or decimal) => number.ToString(null, CultureInfo.InvariantCulture),
            IEnumerable list                                 => $"{{{string.Join(", ", list.Cast<object?>().Select(Format))}}}",
            _                                                => value.ToString()!,
        };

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

    private static Compiled Compile(Library[] libraries)
    {
        using var serviceProvider = ElmToolkitServices
            .AddCqlCompilerServices(new ServiceCollection().AddDebugLogging())
            .BuildServiceProvider(validateScopes: true);
        using var scope = serviceProvider.CreateScope();

        var librarySet = new LibrarySet(libraries);
        var definitions = new CqlDefinitionDictionary();
        scope.ServiceProvider.GetRequiredService<LibrarySetCodeBuilder>().BuildEachLibraryDefinitions(librarySet, definitions).Count().Should().Be(libraries.Length);

        var generator = ElmToolkitServices.Create(NullLoggerFactory.Instance, ElmToolkitConfig.Default);
        var cSharps = generator.LibrarySetCSharpCodeGenerator.GenerateEachLibraryToCSharp(librarySet, definitions).ToArray();
        var assemblies = generator.AssemblyCompiler.CompileEachLibraryToAssemblies(cSharps, librarySet).ToArray();
        return new Compiled(cSharps, assemblies);
    }

    private sealed class Compiled((Library library, string cSharp)[] cSharps, (Library library, AssemblyBinaryWithSourceCode assembly)[] assemblies) : IDisposable
    {
        private readonly LibrarySetInvoker _invoker = new InvocationToolkit()
            .AddAssemblyBinaries(assemblies.Select(a => new AssemblyBinary(a.assembly.AssemblyBytes, a.assembly.DebugSymbolsBytes)))
            .CreateLibrarySetInvoker();

        /// <summary>The generated class of each library, by the library's name.</summary>
        public IReadOnlyDictionary<string, string> CSharp { get; } = cSharps.ToDictionary(c => c.library.identifier.id, c => c.cSharp);

        public LibraryInvoker Library(string name) => _invoker.LibraryInvokers.Single(library => library.Key.Identifier == name).Value;

        /// <summary>The value of a definition of the last library as text, or the name of the exception that it throws.</summary>
        public string Evaluate(string definition)
        {
            try
            {
                return Format(Library(cSharps[^1].library.identifier.id).Definitions[new DefinitionSignature(definition)].Invoke(Context()));
            }
            catch (Exception e)
            {
                return (e.InnerException ?? e).GetType().Name;
            }
        }

        private static CqlContext Context() =>
            FhirCqlContext.ForBundle(now: new DateTimeOffset(2027, 3, 1, 0, 0, 0, TimeSpan.Zero));

        public void Dispose() => _invoker.Dispose();
    }
}
