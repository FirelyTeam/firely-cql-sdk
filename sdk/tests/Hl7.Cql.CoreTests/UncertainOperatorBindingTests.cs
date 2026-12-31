/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CodeGeneration.NET;
using Hl7.Cql.Compiler;
using Hl7.Cql.Compiler.CodeModel;
using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;
using Hl7.Cql.Runtime;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoreTests;

/// <summary>
/// An operator over an uncertainty has the name of the operator over point values. It is chosen for an uncertain operand
/// and never for others: not by the binder, for which a null fits any nullable parameter, and not by C# in the generated
/// code, where a point value converts implicitly to an uncertainty.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class UncertainOperatorBindingTests
{
    private static readonly MethodInfo[] Methods =
        typeof(ICqlOperators).GetMethods(BindingFlags.Public | BindingFlags.Instance).Where(method => !method.IsSpecialName).ToArray();

    private static CqlOperatorsBinder Binder { get; } =
        new(NullLogger<CqlOperatorsBinder>.Instance, FhirTypeResolver.Default, FhirTypeConverter.Default);

    private static bool TakesAnUncertainty(MethodInfo method) => method.GetParameters().Any(parameter => ContainsUncertain(parameter.ParameterType));

    private static bool ContainsUncertain(Type type) =>
        type.IsGenericType
        && (type.GetGenericTypeDefinition() == typeof(CqlUncertain<>) || type.GetGenericArguments().Any(ContainsUncertain));

    /// <summary>The operators that make an uncertainty of other operands.</summary>
    private static readonly HashSet<string> SourcesOfUncertainty =
    [
        nameof(ICqlOperators.DurationBetween), nameof(ICqlOperators.DifferenceBetween),
        nameof(ICqlOperators.Age), nameof(ICqlOperators.AgeAt), nameof(ICqlOperators.CalculateAge), nameof(ICqlOperators.CalculateAgeAt),
        nameof(ICqlOperators.AnyToUncertain),
    ];

    private static readonly Type[] PlainTypes =
    [
        typeof(object), typeof(int?), typeof(long?), typeof(decimal?), typeof(string), typeof(CqlQuantity), typeof(CqlDate),
        typeof(CqlInterval<int?>), typeof(IEnumerable<int?>), typeof(IEnumerable<object>),
    ];

    private static CodeExpression[] Operands(params Type[] types) =>
        [.. types.Select((type, i) => new CodeLocal(type, $"operand{i}")), .. types.Select(type => new CodeConstant(null, type))];

    /// <summary>Every list of arguments to an operator that has <paramref name="parameterCount"/> parameters, up to three.</summary>
    private static IEnumerable<CodeExpression[]> ArgumentLists(CodeExpression[] operands, int parameterCount)
    {
        CodeExpression[] thirdOperands = [new CodeLocal(typeof(int?), "third"), new CodeConstant(null, typeof(string)), new CodeConstant(null, typeof(object))];

        return parameterCount switch
        {
            1 => operands.Select(a => new[] { a }),
            2 => from a in operands from b in operands select new[] { a, b },
            3 => from a in operands from b in operands from c in thirdOperands select new[] { a, b, c },
            _ => [],
        };
    }

    [TestMethod]
    public void Binder_WithoutAnUncertainOperand_PicksNoOperatorOverUncertainties()
    {
        var operands = Operands(PlainTypes);
        var bound = 0;
        var violations = new List<string>();

        foreach (var (name, parameterCount) in Methods.Select(method => (method.Name, method.GetParameters().Length)).Distinct())
            foreach (var arguments in ArgumentLists(operands, parameterCount))
            {
                if (TryBind(name, arguments) is not { Method: var method })
                    continue;

                bound++;
                if (TakesAnUncertainty(method) || (ContainsUncertain(method.ReturnType) && !SourcesOfUncertainty.Contains(name)))
                    violations.Add($"{Describe(name, arguments)} binds to {method}");
            }

        Assert.IsTrue(bound > 10_000, $"Only {bound} argument lists bind.");
        Assert.AreEqual(0, violations.Count, string.Join(Environment.NewLine, violations.Take(10)));
    }

    private static CodeLocal Uncertain { get; } = new(typeof(CqlUncertain<int>?), "uncertain");

    /// <summary>An uncertainty with another one, and on either side of an Integer, a literal and a null.</summary>
    private static CodeExpression[][] Pairs { get; } =
    [
        [Uncertain, Uncertain],
        .. new CodeExpression[]
        {
            new CodeLocal(typeof(int?), "point"), new CodeLocal(typeof(int), "value"), new CodeConstant(-5, typeof(int?)),
            new CodeConstant(-5, typeof(int)), new CodeConstant(null, typeof(int?)), new CodeConstant(null, typeof(object)), new CodeDefault(typeof(int?)),
        }.SelectMany(other => new CodeExpression[][] { [Uncertain, other], [other, Uncertain] }),
    ];

    /// <summary>The operators over uncertainties, each with lists of arguments that it takes.</summary>
    private static (string Name, CodeExpression[][] ArgumentLists)[] UncertainCalls { get; } =
    [
        .. new[] { "Abs", "Negate", "CertainValue", "UncertainToAny" }.Select(name => (name, new CodeExpression[][] { [Uncertain] })),
        .. new[] { "Add", "Subtract", "Multiply", "TruncatedDivide", "Modulo" }.Select(name => (name, Pairs)),
        .. new[] { "Sum", "CertainValues" }.Select(name => (name, new CodeExpression[][] { [new CodeLocal(typeof(IEnumerable<CqlUncertain<int>?>), "list")] })),
        ("In",
        [
            [Uncertain, new CodeLocal(typeof(CqlInterval<int?>), "interval"), new CodeConstant(null, typeof(string))],
            [Uncertain, new CodeLocal(typeof(CqlInterval<int?>), "interval"), new CodeConstant(null, typeof(object))],
            [Uncertain, new CodeConstant(null, typeof(CqlInterval<int?>)), new CodeConstant("day", typeof(string))],
        ]),
    ];

    [TestMethod]
    public void Binder_WithAnUncertainOperand_PicksTheOperatorOverUncertainties()
    {
        CollectionAssert.AreEquivalent(
            Methods.Where(TakesAnUncertainty).Select(method => method.Name).ToList(),
            UncertainCalls.Select(call => call.Name).ToList());

        foreach (var (name, argumentLists) in UncertainCalls)
            foreach (var arguments in argumentLists)
            {
                var call = Binder.BindToMethod(name, arguments, []) as CodeInvoke;

                Assert.IsNotNull(call, Describe(name, arguments));
                Assert.IsTrue(TakesAnUncertainty(call.Method), $"{Describe(name, arguments)} binds to {call.Method}");
            }
    }

    /// <summary>
    /// An uncertainty does not become an Integer or a value of another type on its own, and an object can hold an Integer
    /// as well as an uncertainty.
    /// </summary>
    [TestMethod]
    public void Binder_WithOperandsThatDoNotMatch_FindsNoOperator()
    {
        Assert.IsNull(TryBind("Add", [Uncertain, new CodeLocal(typeof(object), "x")]));
        Assert.IsNull(TryBind("Add", [Uncertain, new CodeLocal(typeof(decimal?), "x")]));
        Assert.IsNull(TryBind("Add", [Uncertain, new CodeLocal(typeof(CqlQuantity), "x")]));
        Assert.IsNull(TryBind("Truncate", [Uncertain]));
        Assert.IsFalse(Binder.TryConvert(Uncertain, typeof(int?), out _));
        Assert.IsFalse(Binder.TryConvert(Uncertain, typeof(string), out _));
    }

    /// <summary>
    /// The operators that only convert uncertainties take no operand that is none, except the one that reads an object,
    /// which nothing but a value of any type binds to.
    /// </summary>
    [TestMethod]
    public void Binder_WithoutAnUncertainOperand_FindsNoConversionOfUncertainties()
    {
        foreach (var name in new[] { "CertainValue", "CertainValues", "UncertainToAny" })
            foreach (var operand in Operands(PlainTypes))
                Assert.IsNull(TryBind(name, [operand]), Describe(name, [operand]));

        Assert.AreEqual(
            typeof(object),
            TryBind("AnyToUncertain", [new CodeLocal(typeof(object), "x")])!.Method.GetParameters().Single().ParameterType);
    }

    [TestMethod]
    [DataRow("Equal")]
    [DataRow("Equivalent")]
    [DataRow("Greater")]
    [DataRow("GreaterOrEqual")]
    [DataRow("Less")]
    [DataRow("LessOrEqual")]
    public void Binder_ComparesAnUncertaintyAsAnObject(string name)
    {
        foreach (var arguments in Pairs)
            CollectionAssert.AreEqual(
                new[] { typeof(object), typeof(object) },
                TryBind(name, arguments)?.Method.GetParameters().Select(parameter => parameter.ParameterType).ToArray(),
                Describe(name, arguments));
    }

    [TestMethod]
    public void Binder_LooksUpAnUncertaintyInAListAsAnElement()
    {
        var list = new CodeLocal(typeof(IEnumerable<>).MakeGenericType(Uncertain.Type), "list");

        Assert.IsFalse(TakesAnUncertaintyByDefinition(TryBind("In", [Uncertain, list])));
        Assert.IsFalse(TakesAnUncertaintyByDefinition(TryBind("In", [Uncertain, list, new CodeConstant(null, typeof(string))])));

        static bool TakesAnUncertaintyByDefinition(CodeInvoke? call) => TakesAnUncertainty(call!.Method.GetGenericMethodDefinition());
    }

    /// <summary>
    /// C# chooses an overload again when it compiles the generated code. For the operators that have an overload over
    /// uncertainties, and for the comparisons, it has to choose the one that the binder chose.
    /// </summary>
    [TestMethod]
    public void GeneratedCalls_ResolveInCSharpToTheMethodOfTheBinder()
    {
        var overloaded = Methods
            .GroupBy(method => method.Name)
            .Where(overloads => overloads.Any(TakesAnUncertainty))
            .SelectMany(overloads => overloads)
            .Concat(Methods.Where(method => method.Name is "Equal" or "Less" or "LessOrEqual" or "Greater" or "GreaterOrEqual"))
            .Select(method => (method.Name, method.GetParameters().Length))
            .Distinct();
        var operands = Operands(
        [
            .. PlainTypes, typeof(CqlUncertain<int>?), typeof(IEnumerable<CqlUncertain<int>?>),
        ]);
        var calls = overloaded
            .SelectMany(o => ArgumentLists(operands, o.Item2).Select(arguments => TryBind(o.Name, arguments)))
            .Concat(UncertainCalls.SelectMany(call => call.ArgumentLists.Select(arguments => TryBind(call.Name, arguments))))
            .OfType<CodeInvoke>()
            .ToList();

        var types = new TypeToCSharpConverter();
        var emitter = new CSharpEmitter(types, new CSharpNamingConventions(types, new TupleMetadataBuilder(), "Calls-1.0.0"));
        var source = new StringBuilder("using System; using System.Linq; using System.Collections.Generic; using Hl7.Cql.Primitives; using Hl7.Cql.Runtime; class C {\n");
        for (var i = 0; i < calls.Count; i++)
        {
            var parameters = calls[i].Arguments.SelectMany(LocalsOf).Distinct().ToList();
            var lambda = new CodeLambda(parameters, calls[i]);
            var names = emitter.GetParameterNames(lambda);
            var declarations = parameters.Select((parameter, p) => $", {types.ToCSharp(parameter.Type)} {names[p]}");
            source.Append($"object M{i}(CqlContext context{string.Concat(declarations)})\n{emitter.EmitBodyBlock(lambda)}\n");
        }

        source.Append('}');

        var tree = CSharpSyntaxTree.ParseText(source.ToString());
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var model = CSharpCompilation
            .Create("Calls", [tree], references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .GetSemanticModel(tree);
        var errors = model.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Take(5).ToList();
        Assert.AreEqual(0, errors.Count, string.Join(Environment.NewLine, errors));

        var emitted = tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().ToList();
        var differences = new List<string>();
        for (var i = 0; i < calls.Count; i++)
        {
            var resolved = emitted[i].DescendantNodes().OfType<InvocationExpressionSyntax>()
                .Select(invocation => (IMethodSymbol)model.GetSymbolInfo(invocation).Symbol!)
                .Select(symbol => symbol.OriginalDefinition.GetDocumentationCommentId())
                .ToList();
            if (!resolved.Contains(IdOf(calls[i].Method)))
                differences.Add($"{calls[i].Method} became {string.Join(", ", resolved)} in {emitted[i]}");
        }

        Assert.IsTrue(calls.Count > 1_000, $"Only {calls.Count} calls bind.");
        Assert.AreEqual(0, differences.Count, $"{differences.Count} of {calls.Count}: {string.Join(Environment.NewLine, differences.Take(10))}");

        string? IdOf(MethodInfo method)
        {
            var operators = model.Compilation.GetTypeByMetadataName(typeof(ICqlOperators).FullName!)!;
            var definition = method.IsGenericMethod ? method.GetGenericMethodDefinition() : method;
            return operators.GetMembers(method.Name).OfType<IMethodSymbol>()
                .Single(symbol => symbol.MetadataToken == definition.MetadataToken)
                .GetDocumentationCommentId();
        }
    }

    private static IEnumerable<CodeLocal> LocalsOf(CodeExpression expression) =>
        expression switch
        {
            CodeLocal local => [local],
            CodeCast cast   => LocalsOf(cast.Operand),
            CodeInvoke call => call.Arguments.SelectMany(LocalsOf),
            _               => [],
        };

    private static string Describe(string name, CodeExpression[] arguments) =>
        $"{name}({string.Join(", ", arguments.Select(argument => $"{argument.GetType().Name} {argument.Type}"))})";

    /// <summary>The call that the binder makes, or null when it finds no operator for the arguments.</summary>
    private static CodeInvoke? TryBind(string name, CodeExpression[] arguments)
    {
        try
        {
            return Binder.BindToMethod(name, arguments, []) as CodeInvoke;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
