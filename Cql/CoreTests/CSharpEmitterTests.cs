/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using Hl7.Cql.Abstractions.Infrastructure;
using Hl7.Cql.CodeGeneration.NET;
using Hl7.Cql.Compiler.CodeModel;
using Hl7.Cql.Primitives;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CoreTests;

/// <summary>
/// A plain-old class used as the target of <see cref="CodeNew"/>/<see cref="CodeMemberInit"/> tests.
/// Kept at namespace scope (not nested in the test class) so <see cref="TypeToCSharpConverter"/>
/// prints its name without a declaring-type prefix.
/// </summary>
internal sealed class CSharpEmitterTestWidget
{
    public CSharpEmitterTestWidget() { }

    public int Count { get; set; }
}

/// <summary>
/// A CQL-tuple-shaped type (derives from <see cref="TupleBaseType"/>, the marker
/// <c>IsTupleBaseType()</c> checks for) used by the <see cref="CodeTupleInit"/> and tuple
/// <see cref="CodeTypeIs"/> tests. Real tuple types are normally reflection-emitted by
/// <c>TupleBuilderCache</c>, but a plain subclass with public properties satisfies the same
/// contract (<c>IsAssignableTo(TupleBaseType)</c> plus <c>GetProperties()</c>) without the
/// ceremony of dynamic IL generation.
/// </summary>
internal sealed class CSharpEmitterTestTuple : TupleBaseType
{
    public int? A { get; set; }

    public string B { get; set; } = null!;
}

/// <summary>
/// <see cref="CSharpEmitterTestTuple"/> with its elements renamed: a different CQL tuple type,
/// whose C# value tuple differs from that of <see cref="CSharpEmitterTestTuple"/> only in its
/// element names.
/// </summary>
internal sealed class CSharpEmitterTestTupleRenamed : TupleBaseType
{
    public int? C { get; set; }

    public string D { get; set; } = null!;
}

/// <summary>Helper invoked by the local-function test so an <see cref="CodeLambda"/> has a real
/// <c>Func&lt;,&gt;</c>-typed parameter to be hoisted into.</summary>
internal static class CSharpEmitterTestHelpers
{
    public static int? ApplyFunc(Func<int, int?> f, int x) => f(x);

    public static bool? IdentityBool(bool? value) => value;

    public static bool IsPositive(int value) => value > 0;

    public static bool Holds(Func<int, bool> predicate, int x) => predicate(x);
}

/// <summary>
/// Unit tests for <see cref="CSharpEmitter"/>: builds small typed-IR trees directly via the
/// <c>Hl7.Cql.Compiler.CodeModel.*</c> node constructors and asserts on the exact C# text the emitter
/// produces. The output shape (variable naming, hoisting, dedup, statement-vs-expression
/// printing) is the contract this component exists to fulfill, so most assertions compare the
/// full emitted block text rather than just checking substrings.
/// </summary>
[TestClass]
public class CSharpEmitterTests
{
    /// <summary>Test stand-in for the scaffolding writer's naming conventions.</summary>
    private sealed class TestNamingConventions : ICSharpNamingConventions
    {
        public string TupleMetadataFieldName(Type tupleType) => "CqlTupleMetadata_TEST";

        public string DefinitionTarget(CodeDefinitionCall dc) => dc.IsLocalLibrary
            ? $"this.{dc.DefinitionName}"
            : $"{dc.LibraryName}_{dc.LibraryVersion.Replace('.', '_')}.Instance.{dc.DefinitionName}";
    }

    private static CSharpEmitter CreateEmitter() => new(
        new TypeToCSharpConverter(),
        new TestNamingConventions());

    /// <summary>Emits a definition body and normalizes line endings so assertions are stable
    /// across checkouts with different <c>core.autocrlf</c> settings.</summary>
    private static string EmitBody(CodeLambda lambda) =>
        CreateEmitter().EmitBodyBlock(lambda).Replace("\r\n", "\n");

    private static readonly MethodInfo MathAbsInt =
        ReflectionUtility.MethodOf(() => Math.Abs(default(int)));

    [TestMethod]
    public void TrivialConstantBody_EmitsReturnStatement()
    {
        var lambda = new CodeLambda([], new CodeConstant(3, typeof(int?)));

        Assert.AreEqual("{\n    return 3;\n}", EmitBody(lambda));
    }

    [TestMethod]
    public void Constants_PrintExpectedLiterals()
    {
        static string EmitConstant(object? value, Type type) =>
            EmitBody(new CodeLambda([], new CodeConstant(value, type)));

        Assert.AreEqual("{\n    return 3;\n}", EmitConstant(3, typeof(int)));
        Assert.AreEqual("{\n    return 3L;\n}", EmitConstant(3L, typeof(long)));
        Assert.AreEqual("{\n    return 3.5m;\n}", EmitConstant(3.5m, typeof(decimal)));
        Assert.AreEqual("{\n    return true;\n}", EmitConstant(true, typeof(bool)));
        Assert.AreEqual("{\n    return \"abc\";\n}", EmitConstant("abc", typeof(string)));
        Assert.AreEqual("{\n    return null;\n}", EmitConstant(null, typeof(object)));
        Assert.AreEqual("{\n    return default;\n}", EmitConstant(null, typeof(string)));
        Assert.AreEqual("{\n    return typeof(string);\n}", EmitConstant(typeof(string), typeof(Type)));
    }

    [TestMethod]
    public void Hoisting_NestedCallsProduceSequentialLocals()
    {
        // Math.Abs(Math.Abs(-5)): the inner call must be hoisted (and named) before the outer
        // one so the outer statement can reference it by name.
        var inner = new CodeInvoke(null, MathAbsInt, new CodeConstant(-5, typeof(int)));
        var outer = new CodeInvoke(null, MathAbsInt, inner);
        var lambda = new CodeLambda([], outer);

        Assert.AreEqual(
            "{\n    int a_ = Math.Abs(-5);\n    int b_ = Math.Abs(a_);\n    return b_;\n}",
            EmitBody(lambda));
    }

    [TestMethod]
    public void Dedup_IdenticalSubexpressionHoistedOnce()
    {
        // Two separately-constructed, but structurally identical, CodeInvoke nodes: the emitter
        // dedups on printed code + type, so only one "Math.Abs(-5)" local is introduced even
        // though it is referenced twice, and the naming sequence stays contiguous (the old
        // pipeline burned a letter per removed duplicate, a deduper artifact dropped in the
        // post-migration cleanup); arrays also print as multi-line collection expressions
        // (see ObjectCreation_NewArrayAndNewArrayBounds).
        var call1 = new CodeInvoke(null, MathAbsInt, new CodeConstant(-5, typeof(int)));
        var call2 = new CodeInvoke(null, MathAbsInt, new CodeConstant(-5, typeof(int)));
        var array = new CodeNewArray(typeof(int), call1, call2);
        var lambda = new CodeLambda([], array);

        Assert.AreEqual(
            "{\n    int a_ = Math.Abs(-5);\n    int[] b_ = [\n        a_,\n        a_,\n    ];\n    return b_;\n}",
            EmitBody(lambda));
    }

    [TestMethod]
    public void LocalFunction_LambdaArgumentPrintsAsLocalFunction()
    {
        var applyFunc = ReflectionUtility.MethodOf(() => CSharpEmitterTestHelpers.ApplyFunc(default!, default));
        var p = new CodeLocal(typeof(int), "n");
        // Casts are pass-through, so the function body returns the cast inline; the
        // function's own generated name comes first in the a_, b_, ... sequence. The body
        // linearizes without hoisting any statement, so the local function prints expression-
        // bodied ("=> expr;", no surrounding blank lines) — the old writer's
        // BuildLambdaOperator/BuildBlockExpression rule, keyed on the body actually being a
        // multi-statement block (see HoistLocalFunction in CSharpEmitter.Scope.cs).
        var innerLambda = new CodeLambda([p], new CodeCast(p, typeof(int?), CodeCastKind.Cast));
        var call = new CodeInvoke(null, applyFunc, innerLambda, new CodeConstant(5, typeof(int)));
        var lambda = new CodeLambda([], call);

        var expected =
            "{\n" +
            "    int? a_(int n) => (int?)n;\n" +
            "    int? b_ = CSharpEmitterTestHelpers.ApplyFunc(a_, 5);\n" +
            "    return b_;\n" +
            "}";
        Assert.AreEqual(expected, EmitBody(lambda));
    }

    [TestMethod]
    public void Conditional_TrivialBranches_PrintsInlineTernary()
    {
        var test = new CodeLocal(typeof(bool), "c");
        var conditional = new CodeConditional(test, new CodeConstant(1, typeof(int)), new CodeConstant(2, typeof(int)), typeof(int));
        var lambda = new CodeLambda([test], conditional);

        Assert.AreEqual(
            "{\n    return (c\n        ? 1\n        : 2);\n}",
            EmitBody(lambda));
    }

    [TestMethod]
    public void Conditional_CompoundBranch_PrintsIfElseStatement()
    {
        var test = new CodeLocal(typeof(bool), "c");
        // The true branch needs its own hoisted statement, so the conditional can no longer
        // print as a single-expression ternary and flattens into native if/else statement
        // form; in tail position the branches return directly (see
        // LinearizeConditionalStatements in CSharpEmitter.Scope.cs).
        var ifTrue = new CodeInvoke(null, MathAbsInt, new CodeConstant(-5, typeof(int)));
        var ifFalse = new CodeConstant(2, typeof(int));
        var conditional = new CodeConditional(test, ifTrue, ifFalse, typeof(int));
        var lambda = new CodeLambda([test], conditional);

        var actual = EmitBody(lambda);

        var expected =
            "{\n" +
            "    if (c)\n" +
            "    {\n" +
            "        int a_ = Math.Abs(-5);\n" +
            "        return a_;\n" +
            "    }\n" +
            "    else\n" +
            "    {\n" +
            "        return 2;\n" +
            "    }\n" +
            "}";
        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void Conditional_DefinitionCallCoalesceWhen_PrintsInline()
    {
        // CountSpineNodes (CSharpEmitter.Scope.cs) was missing a case for CodeDefinitionCall, so
        // it fell to the "any other spine node" default (2) and a when-condition shaped
        // "Coalesce(DefinitionCall, false)" always hoisted into its own zero-arg bool function,
        // where the old pipeline's isSimpleWhen rule (SimplifyExpressionsVisitor.cs's
        // VisitCaseWhenThenExpression: "testVisitor.Assignments.Count <= 1") leaves it fully
        // inline instead — a single definition/function call is exactly one hoist-worth of
        // complexity. The CQL shape is a "case when <boolean expr> then ... else ..." whose
        // when-clause is nullable-boolean-valued: Case()'s "if (caseWhen.Type.
        // IsNullableValueType(out _)) caseWhen = caseWhen.Coalesce();" wraps it in
        // Coalesce(_, false) before it ever reaches the writer. Found via the HEDIS 2025 corpus
        // (AAB_Details and ~130 other libraries all define a "Check_data_source(context)"-shaped
        // guard this way). The printed condition also picks up the old writer's
        // ParenthesizeIfNeeded quirk: "this.Foo(context)" ends with ')' but doesn't start with
        // '(', so the XOR rule wraps it in an extra pair of parens even though it has no
        // whitespace.
        var definitionCall = new CodeDefinitionCall(
            "MyLib", "1.0.0", "Foo", isLocalLibrary: true, [CodeContextParameter.Instance], typeof(bool?));
        var when = new CodeBinary(CodeBinaryOp.Coalesce, definitionCall, new CodeConstant(false, typeof(bool)));
        var ifTrue = new CodeInvoke(null, MathAbsInt, new CodeConstant(-5, typeof(int))); // needs its own hoisted statement
        var ifFalse = new CodeConstant(2, typeof(int));
        var conditional = new CodeConditional(when, ifTrue, ifFalse, typeof(int));
        var lambda = new CodeLambda([], conditional);

        var expected =
            "{\n" +
            "    if ((this.Foo(context)) ?? false)\n" +
            "    {\n" +
            "        int a_ = Math.Abs(-5);\n" +
            "        return a_;\n" +
            "    }\n" +
            "    else\n" +
            "    {\n" +
            "        return 2;\n" +
            "    }\n" +
            "}";
        Assert.AreEqual(expected, EmitBody(lambda));
    }

    [TestMethod]
    public void Conditional_NonSimpleConditionalWhen_PrintsInlineTernary()
    {
        // A when-condition that is itself a NON-simple conditional still prints inline: the
        // old trial visit (SimplifyExpressionsVisitor.VisitConditional over a non-simple
        // conditional) converted it via ToCwt + VisitCaseWhenThenExpression, whose branch
        // contents went to NESTED visitors — only "MakeLet(caseStatementLambda)" landed on
        // the trial visitor, so isSimpleWhen's "Assignments.Count <= 1" held and the when
        // printed as the raw unvisited ternary, branches and all (see CountSpineNodes'
        // CodeConditional => 1 arm in CSharpEmitter.Scope.cs). Found via the HEDIS 2025
        // corpus (TRC_Elements/IET_Elements/AISE_Reporting/HEDIS's
        // "if (((X) ?? false ? A : B))" when-conditions).
        var isNullOrEmpty = ReflectionUtility.MethodOf(() => string.IsNullOrEmpty(default!));
        var c = new CodeLocal(typeof(bool), "c");
        var s = new CodeLocal(typeof(string), "s");
        // Non-simple: the true branch is a call, which would hoist if linearized.
        var when = new CodeConditional(c,
            new CodeInvoke(null, isNullOrEmpty, s), new CodeConstant(false, typeof(bool)), typeof(bool));
        var ifTrue = new CodeInvoke(null, MathAbsInt, new CodeConstant(-5, typeof(int))); // forces statement form
        var conditional = new CodeConditional(when, ifTrue, new CodeConstant(2, typeof(int)), typeof(int));
        var lambda = new CodeLambda([c, s], conditional);

        var expected =
            "{\n" +
            "    if ((c\n" +
            "        ? string.IsNullOrEmpty(s)\n" +
            "        : false))\n" +
            "    {\n" +
            "        int a_ = Math.Abs(-5);\n" +
            "        return a_;\n" +
            "    }\n" +
            "    else\n" +
            "    {\n" +
            "        return 2;\n" +
            "    }\n" +
            "}";
        Assert.AreEqual(expected, EmitBody(lambda));
    }

    [TestMethod]
    public void IfChain_TailPosition_PrintsReturningIfElseChain()
    {
        // If-chains flatten into the same native if/else statement form as a compound
        // conditional (see LinearizeConditionalStatements in CSharpEmitter.Scope.cs); in
        // tail position the branches return directly, with no result local.
        var when = new CodeLocal(typeof(bool), "w");
        var chain = new CodeIfChain(
            [(when, new CodeConstant(1, typeof(int)))],
            new CodeConstant(2, typeof(int)),
            typeof(int));
        var lambda = new CodeLambda([when], chain);

        var expected =
            "{\n" +
            "    if (w)\n" +
            "    {\n" +
            "        return 1;\n" +
            "    }\n" +
            "    else\n" +
            "    {\n" +
            "        return 2;\n" +
            "    }\n" +
            "}";
        Assert.AreEqual(expected, EmitBody(lambda));
    }

    [TestMethod]
    public void Conditional_NonTailPosition_AssignsDeclaredResultLocal()
    {
        // A statement-form conditional whose value feeds a later expression declares a
        // result local up front and assigns it in every branch; the consumer references the
        // local. (The result local's name allocates when the conditional is linearized, the
        // consumer's when it hoists, and branch interiors render deferred — hence c_ inside
        // the branch after b_ outside it, the block-before-interior naming convention.)
        var c = new CodeLocal(typeof(bool), "c");
        var conditional = new CodeConditional(c,
            new CodeInvoke(null, MathAbsInt, new CodeConstant(-5, typeof(int))),
            new CodeConstant(2, typeof(int)), typeof(int));
        var outer = new CodeInvoke(null, MathAbsInt, conditional);
        var lambda = new CodeLambda([c], outer);

        var expected =
            "{\n" +
            "    int a_;\n" +
            "    if (c)\n" +
            "    {\n" +
            "        int c_ = Math.Abs(-5);\n" +
            "        a_ = c_;\n" +
            "    }\n" +
            "    else\n" +
            "    {\n" +
            "        a_ = 2;\n" +
            "    }\n" +
            "    int b_ = Math.Abs(a_);\n" +
            "    return b_;\n" +
            "}";
        Assert.AreEqual(expected, EmitBody(lambda));
    }

    [TestMethod]
    public void IfChain_LaterConditionWithStatements_NestsInElse()
    {
        // A later condition above the inline budget (two calls here) may only evaluate after
        // all earlier conditions tested false, so the chain continues nested inside the else
        // block — the condition's statements print there, before a fresh if. (The old
        // pipeline got this laziness by wrapping such conditions in zero-argument bool
        // functions.)
        var concat = ReflectionUtility.MethodOf(() => string.Concat(default!, default!));
        var isNullOrEmpty = ReflectionUtility.MethodOf(() => string.IsNullOrEmpty(default!));
        var w = new CodeLocal(typeof(bool), "w");
        var s = new CodeLocal(typeof(string), "s");
        var when2 = new CodeInvoke(null, isNullOrEmpty, new CodeInvoke(null, concat, s, s));
        var chain = new CodeIfChain(
            [(w, new CodeConstant(1, typeof(int))), (when2, new CodeConstant(2, typeof(int)))],
            new CodeConstant(3, typeof(int)),
            typeof(int));
        var lambda = new CodeLambda([w, s], chain);

        var expected =
            "{\n" +
            "    if (w)\n" +
            "    {\n" +
            "        return 1;\n" +
            "    }\n" +
            "    else\n" +
            "    {\n" +
            "        string a_ = string.Concat(s, s);\n" +
            "        bool b_ = string.IsNullOrEmpty(a_);\n" +
            "        if (b_)\n" +
            "        {\n" +
            "            return 2;\n" +
            "        }\n" +
            "        else\n" +
            "        {\n" +
            "            return 3;\n" +
            "        }\n" +
            "    }\n" +
            "}";
        Assert.AreEqual(expected, EmitBody(lambda));
    }

    // The tests below build a conditional that prints as an inline ternary by its branches
    // alone, and put a node that only prints as statements (an if-chain or a type switch) where
    // an inline print would reach it. The emitter prints such a conditional in statement form.

    private static readonly MethodInfo IsPositive =
        ReflectionUtility.MethodOf(() => CSharpEmitterTestHelpers.IsPositive(default));

    private static readonly MethodInfo Holds =
        ReflectionUtility.MethodOf(() => CSharpEmitterTestHelpers.Holds(default!, default));

    /// <summary><c>if (w) 1 else 2</c> as an if-chain, the node an ELM <c>Case</c> becomes.</summary>
    private static CodeIfChain OneOrTwo(CodeLocal w) =>
        new([(w, new CodeConstant(1, typeof(int)))], new CodeConstant(2, typeof(int)), typeof(int));

    /// <summary><c>test ? 10 : 20</c>: both branches are constants.</summary>
    private static CodeConditional TenOrTwenty(CodeExpression test) =>
        new(test, new CodeConstant(10, typeof(int)), new CodeConstant(20, typeof(int)), typeof(int));

    [TestMethod]
    public void Conditional_IfChainInTest_PrintsStatementForm()
    {
        var w = new CodeLocal(typeof(bool), "w");
        var conditional = TenOrTwenty(new CodeInvoke(null, IsPositive, OneOrTwo(w)));

        var expected =
            "{\n" +
            "    int a_;\n" +
            "    if (w)\n" +
            "    {\n" +
            "        a_ = 1;\n" +
            "    }\n" +
            "    else\n" +
            "    {\n" +
            "        a_ = 2;\n" +
            "    }\n" +
            "    bool b_ = CSharpEmitterTestHelpers.IsPositive(a_);\n" +
            "    if (b_)\n" +
            "    {\n" +
            "        return 10;\n" +
            "    }\n" +
            "    else\n" +
            "    {\n" +
            "        return 20;\n" +
            "    }\n" +
            "}";
        var body = EmitBody(new CodeLambda([w], conditional));
        Assert.AreEqual(expected, body);
        AssertParsesAsMethodBody(body, "int", "bool w");
    }

    [TestMethod]
    public void Conditional_IfChainInLambdaInTest_PrintsLocalFunction()
    {
        // An inline print of the test would print the lambda as a lambda expression, and its
        // body with it.
        var w = new CodeLocal(typeof(bool), "w");
        var n = new CodeLocal(typeof(int), "n");
        var chain = new CodeIfChain(
            [(w, new CodeInvoke(null, IsPositive, n))],
            new CodeConstant(false, typeof(bool)),
            typeof(bool));
        var test = new CodeInvoke(null, Holds, new CodeLambda([n], chain), new CodeConstant(1, typeof(int)));

        var expected =
            "{\n" +
            "\n" +
            "    bool a_(int n) {\n" +
            "        if (w)\n" +
            "        {\n" +
            "            bool c_ = CSharpEmitterTestHelpers.IsPositive(n);\n" +
            "            return c_;\n" +
            "        }\n" +
            "        else\n" +
            "        {\n" +
            "            return false;\n" +
            "        }\n" +
            "    }\n" +
            "\n" +
            "    bool b_ = CSharpEmitterTestHelpers.Holds(a_, 1);\n" +
            "    if (b_)\n" +
            "    {\n" +
            "        return 10;\n" +
            "    }\n" +
            "    else\n" +
            "    {\n" +
            "        return 20;\n" +
            "    }\n" +
            "}";
        var body = EmitBody(new CodeLambda([w], TenOrTwenty(test)));
        Assert.AreEqual(expected, body);
        AssertParsesAsMethodBody(body, "int", "bool w");
    }

    [TestMethod]
    public void Conditional_TypeSwitchInTest_PrintsStatementForm()
    {
        var o = new CodeLocal(typeof(object), "o");
        var asString = new CodeLocal(typeof(string), isNotNull: true);
        var typeSwitch = new CodeTypeSwitch(
            o,
            [new CodeTypeSwitchArm(asString, new CodeProperty(asString, StringLength))],
            new CodeConstant(0, typeof(int)),
            typeof(int));

        var expected =
            "{\n" +
            "    int b_ = o is string a_ ? a_.Length : 0;\n" +
            "    bool c_ = CSharpEmitterTestHelpers.IsPositive(b_);\n" +
            "    if (c_)\n" +
            "    {\n" +
            "        return 10;\n" +
            "    }\n" +
            "    else\n" +
            "    {\n" +
            "        return 20;\n" +
            "    }\n" +
            "}";
        var body = EmitBody(new CodeLambda([o], TenOrTwenty(new CodeInvoke(null, IsPositive, typeSwitch))));
        Assert.AreEqual(expected, body);
        AssertParsesAsMethodBody(body, "int", "object o");
    }

    [TestMethod]
    public void Conditional_BranchIsAConditionalWithAnIfChainInItsTest_PrintsStatementForm()
    {
        // The true branch is itself a conditional with constant branches, so by its branches
        // the outer conditional prints inline too.
        var c = new CodeLocal(typeof(bool), "c");
        var w = new CodeLocal(typeof(bool), "w");
        var nested = TenOrTwenty(new CodeInvoke(null, IsPositive, OneOrTwo(w)));
        var conditional = new CodeConditional(c, nested, new CodeConstant(30, typeof(int)), typeof(int));

        var expected =
            "{\n" +
            "    if (c)\n" +
            "    {\n" +
            "        int a_;\n" +
            "        if (w)\n" +
            "        {\n" +
            "            a_ = 1;\n" +
            "        }\n" +
            "        else\n" +
            "        {\n" +
            "            a_ = 2;\n" +
            "        }\n" +
            "        bool b_ = CSharpEmitterTestHelpers.IsPositive(a_);\n" +
            "        if (b_)\n" +
            "        {\n" +
            "            return 10;\n" +
            "        }\n" +
            "        else\n" +
            "        {\n" +
            "            return 20;\n" +
            "        }\n" +
            "    }\n" +
            "    else\n" +
            "    {\n" +
            "        return 30;\n" +
            "    }\n" +
            "}";
        var body = EmitBody(new CodeLambda([c, w], conditional));
        Assert.AreEqual(expected, body);
        AssertParsesAsMethodBody(body, "int", "bool c, bool w");
    }

    [TestMethod]
    public void IfChain_ConditionIsAConditionalWithAnIfChainBranch_PrintsConditionAsStatements()
    {
        // A conditional counts as one hoist in the budget of an inline condition (see
        // Conditional_NonSimpleConditionalWhen_PrintsInlineTernary), whatever its branches hold.
        var c = new CodeLocal(typeof(bool), "c");
        var w = new CodeLocal(typeof(bool), "w");
        var chain = new CodeIfChain(
            [(w, new CodeConstant(true, typeof(bool)))],
            new CodeConstant(false, typeof(bool)),
            typeof(bool));
        var when = new CodeConditional(c, chain, new CodeConstant(false, typeof(bool)), typeof(bool));
        var ifTrue = new CodeInvoke(null, MathAbsInt, new CodeConstant(-5, typeof(int))); // forces statement form
        var conditional = new CodeConditional(when, ifTrue, new CodeConstant(2, typeof(int)), typeof(int));

        var expected =
            "{\n" +
            "    bool a_;\n" +
            "    if (c)\n" +
            "    {\n" +
            "        bool b_;\n" +
            "        if (w)\n" +
            "        {\n" +
            "            b_ = true;\n" +
            "        }\n" +
            "        else\n" +
            "        {\n" +
            "            b_ = false;\n" +
            "        }\n" +
            "        a_ = b_;\n" +
            "    }\n" +
            "    else\n" +
            "    {\n" +
            "        a_ = false;\n" +
            "    }\n" +
            "    if (a_)\n" +
            "    {\n" +
            "        int c_ = Math.Abs(-5);\n" +
            "        return c_;\n" +
            "    }\n" +
            "    else\n" +
            "    {\n" +
            "        return 2;\n" +
            "    }\n" +
            "}";
        var body = EmitBody(new CodeLambda([c, w], conditional));
        Assert.AreEqual(expected, body);
        AssertParsesAsMethodBody(body, "int", "bool c, bool w");
    }

    [TestMethod]
    public void TypeSwitch_ArmHoldsAConditionalWithAnIfChainBranch_PrintsIfChainOverDeclarationPatterns()
    {
        // The arm's value is a cast, not a conditional, and stays within the budget of an inline
        // condition, so by that rule alone the switch prints as one expression.
        var o = new CodeLocal(typeof(object), "o");
        var c = new CodeLocal(typeof(bool), "c");
        var w = new CodeLocal(typeof(bool), "w");
        var asString = new CodeLocal(typeof(string), isNotNull: true);
        var armValue = new CodeCast(
            new CodeConditional(c, OneOrTwo(w), new CodeConstant(0, typeof(int)), typeof(int)),
            typeof(object),
            CodeCastKind.Cast);
        var typeSwitch = new CodeTypeSwitch(
            o,
            [new CodeTypeSwitchArm(asString, armValue)],
            new CodeConstant(null, typeof(object)),
            typeof(object));

        var expected =
            "{\n" +
            "    if (o is string a_)\n" +
            "    {\n" +
            "        int b_;\n" +
            "        if (c)\n" +
            "        {\n" +
            "            int c_;\n" +
            "            if (w)\n" +
            "            {\n" +
            "                c_ = 1;\n" +
            "            }\n" +
            "            else\n" +
            "            {\n" +
            "                c_ = 2;\n" +
            "            }\n" +
            "            b_ = c_;\n" +
            "        }\n" +
            "        else\n" +
            "        {\n" +
            "            b_ = 0;\n" +
            "        }\n" +
            "        return b_;\n" +
            "    }\n" +
            "    else\n" +
            "    {\n" +
            "        return null;\n" +
            "    }\n" +
            "}";
        var body = EmitBody(new CodeLambda([o, c, w], typeSwitch));
        Assert.AreEqual(expected, body);
        AssertParsesAsMethodBody(body, "object", "object o, bool c, bool w");
    }

    [TestMethod]
    public void Conditional_IfChainBehindAConstantTest_PrintsInlineTernary()
    {
        // The emitter drops the branch a constant test rules out before it prints, so a node in
        // that branch does not decide the form.
        var w = new CodeLocal(typeof(bool), "w");
        var behindConstantTest = new CodeConditional(
            new CodeConstant(true, typeof(bool)),
            w,
            new CodeInvoke(null, IsPositive, OneOrTwo(w)),
            typeof(bool));

        var body = EmitBody(new CodeLambda([w], TenOrTwenty(behindConstantTest)));

        Assert.AreEqual("{\n    return (w\n        ? 10\n        : 20);\n}", body);
        AssertParsesAsMethodBody(body, "int", "bool w");
    }

    [TestMethod]
    public void TypeSwitch_InlineArms_PrintsSwitchExpression()
    {
        // Each arm reads off the narrowed variable, which is never null, so the access is plain.
        var o = new CodeLocal(typeof(object), "o");
        var asString = new CodeLocal(typeof(string), isNotNull: true);
        var asVersion = new CodeLocal(typeof(Version), isNotNull: true);
        var typeSwitch = new CodeTypeSwitch(
            o,
            [
                new CodeTypeSwitchArm(asString, new CodeProperty(asString, StringLength)),
                new CodeTypeSwitchArm(asVersion, new CodeProperty(asVersion, VersionMajor)),
            ],
            new CodeConstant(null, typeof(int?)),
            typeof(int?));

        var expected =
            "{\n" +
            "    return o switch\n" +
            "    {\n" +
            "        string a_ => a_.Length,\n" +
            "        Version b_ => b_.Major,\n" +
            "        _ => null,\n" +
            "    };\n" +
            "}";
        var body = EmitBody(new CodeLambda([o], typeSwitch));
        Assert.AreEqual(expected, body);
        AssertParsesAsMethodBody(body, "int?", "object o");
    }

    [TestMethod]
    public void TypeSwitch_SingleArm_PrintsConditionalOverADeclarationPattern()
    {
        // An operand that would print in place is hoisted first, so every test sees one value.
        var e = new CodeLocal(typeof(Exception), "e");
        var innerException = ReflectionUtility.PropertyOf(() => default(Exception)!.InnerException);
        var paramName = ReflectionUtility.PropertyOf(() => default(ArgumentException)!.ParamName);
        var asArgument = new CodeLocal(typeof(ArgumentException), isNotNull: true);
        var typeSwitch = new CodeTypeSwitch(
            new CodeProperty(e, innerException),
            [new CodeTypeSwitchArm(asArgument, new CodeProperty(asArgument, paramName))],
            new CodeConstant(null, typeof(string)),
            typeof(string));

        var expected =
            "{\n" +
            "    Exception a_ = e.InnerException;\n" +
            "    return a_ is ArgumentException b_ ? b_.ParamName : null;\n" +
            "}";
        var body = EmitBody(new CodeLambda([e], typeSwitch));
        Assert.AreEqual(expected, body);
        AssertParsesAsMethodBody(body, "string", "Exception e");
    }

    [TestMethod]
    public void TypeSwitch_OperandCastToObject_TestsTheVariableItself()
    {
        // A cast to object prints as nothing, so the operand already prints as a variable and is
        // not copied into another one.
        var e = new CodeLocal(typeof(Exception), "e");
        var paramName = ReflectionUtility.PropertyOf(() => default(ArgumentException)!.ParamName);
        var asArgument = new CodeLocal(typeof(ArgumentException), isNotNull: true);
        var typeSwitch = new CodeTypeSwitch(
            new CodeCast(e, typeof(object), CodeCastKind.Cast),
            [new CodeTypeSwitchArm(asArgument, new CodeProperty(asArgument, paramName))],
            new CodeConstant(null, typeof(string)),
            typeof(string));

        var expected =
            "{\n" +
            "    return e is ArgumentException a_ ? a_.ParamName : null;\n" +
            "}";
        var body = EmitBody(new CodeLambda([e], typeSwitch));
        Assert.AreEqual(expected, body);
        AssertParsesAsMethodBody(body, "string", "Exception e");
    }

    [TestMethod]
    public void TypeSwitch_OperandOfASealedClassTestedForAnInterfaceItLacks_IsHoistedAsObject()
    {
        // string is sealed and not IFormattable, so "s is IFormattable" can never match and C#
        // rejects it (CS8121). The operand is hoisted into a variable of its IR type, object.
        var s = new CodeLocal(typeof(string), "s");
        var asFormattable = new CodeLocal(typeof(IFormattable), isNotNull: true);
        var typeSwitch = new CodeTypeSwitch(
            new CodeCast(s, typeof(object), CodeCastKind.Cast),
            [new CodeTypeSwitchArm(asFormattable, new CodeConstant(1, typeof(int?)))],
            new CodeConstant(null, typeof(int?)),
            typeof(int?));

        var body = EmitBody(new CodeLambda([s], typeSwitch));
        StringAssert.Contains(body, "object a_ = s;");
        StringAssert.Contains(body, "a_ is IFormattable");
        Assert.IsFalse(body.Contains("s is IFormattable"), body);
        AssertParsesAsMethodBody(body, "int?", "string s");
    }

    [TestMethod]
    public void TypeSwitch_ArmWithStatements_PrintsIfChainOverDeclarationPatterns()
    {
        // An arm above the inline budget needs its own statements, so the switch becomes an if
        // chain; the patterns test the one hoisted operand and bind the narrowed variables.
        var o = new CodeLocal(typeof(object), "o");
        var asString = new CodeLocal(typeof(string), isNotNull: true);
        var asVersion = new CodeLocal(typeof(Version), isNotNull: true);
        var twoCalls = new CodeInvoke(null, MathAbsInt, new CodeInvoke(null, MathAbsInt, new CodeProperty(asString, StringLength)));
        var typeSwitch = new CodeTypeSwitch(
            o,
            [
                new CodeTypeSwitchArm(asString, new CodeCast(twoCalls, typeof(int?), CodeCastKind.Cast)),
                new CodeTypeSwitchArm(asVersion, new CodeCast(new CodeProperty(asVersion, VersionMajor), typeof(int?), CodeCastKind.Cast)),
            ],
            new CodeConstant(null, typeof(int?)),
            typeof(int?));
        var outer = new CodeInvoke(null, ReflectionUtility.MethodOf(() => Nullable.Equals(default(int?), default(int?))), typeSwitch, new CodeConstant(1, typeof(int?)));

        var expected =
            "{\n" +
            "    int? c_;\n" +
            "    if (o is string a_)\n" +
            "    {\n" +
            "        int e_ = Math.Abs(a_.Length);\n" +
            "        int f_ = Math.Abs(e_);\n" +
            "        c_ = (int?)f_;\n" +
            "    }\n" +
            "    else if (o is Version b_)\n" +
            "    {\n" +
            "        c_ = (int?)b_.Major;\n" +
            "    }\n" +
            "    else\n" +
            "    {\n" +
            "        c_ = default;\n" +
            "    }\n" +
            "    bool d_ = Nullable.Equals<int>(c_, 1);\n" +
            "    return d_;\n" +
            "}";
        var body = EmitBody(new CodeLambda([o], outer));
        Assert.AreEqual(expected, body);
        AssertParsesAsMethodBody(body, "bool", "object o");
    }

    [TestMethod]
    public void TypeSwitch_Repeated_ReusesTheFirstLocal()
    {
        // Two reads of the same choice element build two switches with their own narrowed
        // locals; they differ only in the names those get, so the second reuses the first.
        var o = new CodeLocal(typeof(object), "o");
        CodeTypeSwitch LengthOrMajor()
        {
            var asString = new CodeLocal(typeof(string), isNotNull: true);
            var asVersion = new CodeLocal(typeof(Version), isNotNull: true);
            return new CodeTypeSwitch(
                o,
                [
                    new CodeTypeSwitchArm(asString, new CodeCast(new CodeProperty(asString, StringLength), typeof(int?), CodeCastKind.Cast)),
                    new CodeTypeSwitchArm(asVersion, new CodeCast(new CodeProperty(asVersion, VersionMajor), typeof(int?), CodeCastKind.Cast)),
                ],
                new CodeConstant(null, typeof(int?)),
                typeof(int?));
        }
        var outer = new CodeInvoke(null, ReflectionUtility.MethodOf(() => Nullable.Equals(default(int?), default(int?))), LengthOrMajor(), LengthOrMajor());

        var expected =
            "{\n" +
            "    int? c_ = o switch\n" +
            "    {\n" +
            "        string a_ => (int?)a_.Length,\n" +
            "        Version b_ => (int?)b_.Major,\n" +
            "        _ => null,\n" +
            "    };\n" +
            "    bool d_ = Nullable.Equals<int>(c_, c_);\n" +
            "    return d_;\n" +
            "}";
        var body = EmitBody(new CodeLambda([o], outer));
        Assert.AreEqual(expected, body);
        AssertParsesAsMethodBody(body, "bool", "object o");
    }

    private static readonly PropertyInfo StringLength =
        ReflectionUtility.PropertyOf(() => default(string)!.Length);

    private static readonly PropertyInfo VersionMajor =
        ReflectionUtility.PropertyOf(() => default(Version)!.Major);

    /// <summary>
    /// Asserts that <paramref name="body"/> is a syntactically valid body for a method returning
    /// <paramref name="returnType"/> with <paramref name="parameters"/>: the string assertions pin
    /// the shape, this pins that the shape is C#. It checks syntax only: pattern-variable scope and
    /// definite assignment are checked where generated libraries are compiled.
    /// </summary>
    private static void AssertParsesAsMethodBody(string body, string returnType, string parameters)
    {
        var tree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText($"class C {{ {returnType} M({parameters}) {body} }}");
        var errors = tree.GetDiagnostics().Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error).ToList();
        Assert.AreEqual(0, errors.Count, string.Join("\n", errors) + "\n" + body);
    }

    [TestMethod]
    public void Property_Instance_NullConditional_And_Static()
    {
        var stringLength = ReflectionUtility.PropertyOf(() => default(string)!.Length);
        var x = new CodeLocal(typeof(string), "x");

        var instance = new CodeProperty(x, stringLength, nullConditional: false);
        Assert.AreEqual(
            "{\n    return x.Length;\n}",
            EmitBody(new CodeLambda([x], instance)));
        Assert.AreEqual(typeof(int), instance.Type);

        var nullConditional = new CodeProperty(x, stringLength, nullConditional: true);
        Assert.AreEqual(typeof(int?), nullConditional.Type);
        Assert.AreEqual(
            "{\n    int? a_ = x?.Length;\n    return a_;\n}",
            EmitBody(new CodeLambda([x], nullConditional)));

        var newLine = ReflectionUtility.PropertyOf(() => Environment.NewLine);
        var staticProperty = new CodeProperty(null, newLine);
        Assert.AreEqual(
            "{\n    return Environment.NewLine;\n}",
            EmitBody(new CodeLambda([], staticProperty)));
    }

    [TestMethod]
    public void Cast_ExplicitAndAs()
    {
        var explicitCast = new CodeCast(new CodeConstant(3, typeof(int)), typeof(long), CodeCastKind.Cast);
        Assert.AreEqual(
            "{\n    return (long)3;\n}",
            EmitBody(new CodeLambda([], explicitCast)));

        var o = new CodeLocal(typeof(object), "o");
        var safeCast = new CodeCast(o, typeof(string), CodeCastKind.As);
        Assert.AreEqual(
            "{\n    return o as string;\n}",
            EmitBody(new CodeLambda([o], safeCast)));
    }

    [TestMethod]
    public void Cast_OfNullConstant_CollapsesToDefaultLiteral()
    {
        // ElmAsExpression.Reduce() (Cql.Compiler/Expressions/ElmAsExpression.cs): "if
        // (Expression is ConstantExpression { Value: null }) return Constant(null, AsType);" —
        // an As/Cast wrapping an ALREADY-CONSTANT null collapses to a plain null constant of the
        // cast's own target type, printing as a bare "default" — not "null as T"/"(T)null". This
        // is the shape produced by the old As() branch that resolves a plain type NAME (as
        // opposed to a nested type-specifier): its operand goes through the ordinary ELM Null
        // dispatch ("Null e => NullExpression.ForType(TypeFor(e)!)", a real ConstantExpression),
        // not the asTypeSpecifier branch's special-cased Expression.Default(type).
        var castOfNullConstant = new CodeCast(new CodeConstant(null, typeof(object)), typeof(int?), CodeCastKind.As);
        Assert.AreEqual(
            "{\n    return default;\n}",
            EmitBody(new CodeLambda([], castOfNullConstant)));

        // An CodeDefault operand (the OTHER As() branch — a Null CQL operand under an
        // asTypeSpecifier, which builds Expression.Default(type) directly, never a
        // ConstantExpression) does NOT qualify for the collapse and keeps printing "null as T",
        // matching Cast_ExplicitAndAs's plain "as" case.
        var castOfDefault = new CodeCast(new CodeDefault(typeof(int?)), typeof(int?), CodeCastKind.As);
        Assert.AreEqual(
            "{\n    return null as int?;\n}",
            EmitBody(new CodeLambda([], castOfDefault)));
    }

    /// <summary>A null as ELM from the reference translator gives it: a cast, to the type an <c>As</c> names, of
    /// the null constant.</summary>
    private static CodeCast NullOf(Type type) =>
        new(new CodeConstant(null, typeof(object)), type, CodeCastKind.As);

    /// <summary><c>NullOf(type) ?? NullOf(type)</c>, which prints as its right operand alone.</summary>
    private static CodeBinary CoalesceOfNulls(Type type) =>
        new(CodeBinaryOp.Coalesce, NullOf(type), NullOf(type));

    private static readonly MethodInfo ConcatStrings =
        ReflectionUtility.MethodOf(() => string.Concat(default(string), default(string)));

    /// <summary>
    /// <c>string.Concat</c> has overloads that a bare <c>default</c> fits as well, so the call compiles only when
    /// each null carries the parameter's type.
    /// </summary>
    [DataTestMethod]
    [DataRow(false, DisplayName = "the cast itself")]
    [DataRow(true, DisplayName = "a coalesce that prints as a null")]
    public void NullOfNamedType_AsAnArgument_CarriesTheParameterType(bool throughCoalesce)
    {
        CodeExpression @null = throughCoalesce ? CoalesceOfNulls(typeof(string)) : NullOf(typeof(string));
        var emitted = EmitBody(new CodeLambda([], new CodeInvoke(null, ConcatStrings, @null, @null)));

        Assert.AreEqual("{\n    string a_ = string.Concat((string)default, (string)default);\n    return a_;\n}", emitted);
        AssertCompiles(emitted, "", "string");
    }

    [TestMethod]
    public void NullOfNamedType_UpcastToObject_AsAnArgument_CarriesTheParameterType()
    {
        var referenceEquals = ReflectionUtility.MethodOf(() => ReferenceEquals(null, null));
        var upcast = new CodeCast(NullOf(typeof(string)), typeof(object), CodeCastKind.Cast);
        var emitted = EmitBody(new CodeLambda([], new CodeInvoke(null, referenceEquals, upcast, upcast)));

        Assert.AreEqual("{\n    bool a_ = object.ReferenceEquals((object)default, (object)default);\n    return a_;\n}", emitted);
        AssertCompiles(emitted, "", "bool");
    }

    [TestMethod]
    public void NullOfNamedType_LeftOfACoalesce_FoldsToTheRight()
    {
        var coalesce = new CodeBinary(CodeBinaryOp.Coalesce, NullOf(typeof(string)), new CodeConstant("a", typeof(string)));
        var emitted = EmitBody(new CodeLambda([], coalesce));

        Assert.AreEqual("{\n    return \"a\";\n}", emitted);
        AssertCompiles(emitted, "", "string");
    }

    [TestMethod]
    public void NullOfNamedType_AsTheTestOfAConditional_FoldsToTheElseBranch()
    {
        var test = new CodeBinary(CodeBinaryOp.Coalesce, NullOf(typeof(bool?)), new CodeConstant(false, typeof(bool)));
        var conditional = new CodeConditional(test, new CodeConstant(1, typeof(int?)), new CodeConstant(2, typeof(int?)), typeof(int?));
        var emitted = EmitBody(new CodeLambda([], conditional));

        Assert.AreEqual("{\n    return 2;\n}", emitted);
        AssertCompiles(emitted, "", "int?");
    }

    [DataTestMethod]
    [DataRow(false, DisplayName = "the cast itself")]
    [DataRow(true, DisplayName = "a coalesce that prints as a null")]
    public void NullOfNamedType_ComparedWithNull_FoldsToTrue(bool throughCoalesce)
    {
        CodeExpression @null = throughCoalesce ? CoalesceOfNulls(typeof(int?)) : NullOf(typeof(int?));
        var emitted = EmitBody(new CodeLambda([], new CodeBinary(CodeBinaryOp.Equal, @null, new CodeConstant(null, typeof(int?)))));

        Assert.AreEqual("{\n    return true;\n}", emitted);
        AssertCompiles(emitted, "", "bool");
    }

    [DataTestMethod]
    [DataRow(false, DisplayName = "the cast itself")]
    [DataRow(true, DisplayName = "a coalesce that prints as a null")]
    public void NullOfNamedType_AsAPropertyReceiver_PrintsWithItsType(bool throughCoalesce)
    {
        CodeExpression @null = throughCoalesce ? CoalesceOfNulls(typeof(string)) : NullOf(typeof(string));
        var emitted = EmitBody(new CodeLambda([], new CodeProperty(@null, StringLength, nullConditional: true)));

        Assert.AreEqual("{\n    int? a_ = default(string)?.Length;\n    return a_;\n}", emitted);
        AssertCompiles(emitted, "", "int?");
    }

    [TestMethod]
    public void Cast_ToObject_NeverPrints()
    {
        // Casts to object never print: the conversion is always implicit in C# (an implicit
        // reference conversion for reference types, boxing for value types), so the cast token
        // is pure noise. (The old pipeline let a subset survive — ELM "as"-operator casts over
        // reference-typed operands — purely because of a visitor-ordering accident; that quirk
        // was dropped in the post-migration cleanup.)
        var s = new CodeLocal(typeof(string), "s");
        Assert.AreEqual(
            "{\n    return s;\n}",
            EmitBody(new CodeLambda([s], new CodeCast(s, typeof(object), CodeCastKind.As))));

        var i = new CodeLocal(typeof(int?), "i");
        Assert.AreEqual(
            "{\n    return i;\n}",
            EmitBody(new CodeLambda([i], new CodeCast(i, typeof(object), CodeCastKind.As))));
    }

    [TestMethod]
    public void Cast_ObjectRoutingPeephole()
    {
        // A bool constant typed as object prints as its bare literal ("true"), whose static
        // type is bool -- not object. bool has no direct C# conversion to decimal?, so the
        // emitter must route the cast through object to avoid a CS0030 in the generated code.
        var cast = new CodeCast(new CodeConstant(true, typeof(object)), typeof(decimal?), CodeCastKind.Cast);
        var lambda = new CodeLambda([], cast);

        Assert.AreEqual(
            "{\n    return (decimal?)((object)true);\n}",
            EmitBody(lambda));
    }

    [TestMethod]
    [DataRow(typeof(CqlDate), typeof(CqlDateTime), "((object)x) as CqlDateTime", DisplayName = "unrelated classes")]
    [DataRow(typeof(bool), typeof(decimal?), "((object)x) as decimal?", DisplayName = "bool to a number")]
    [DataRow(typeof(string), typeof(int?), "((object)x) as int?", DisplayName = "string to a number")]
    [DataRow(typeof(string), typeof(Hl7.Fhir.Model.Canonical), "((object)x) as Canonical", DisplayName = "user-defined conversion")]
    [DataRow(typeof(CqlDateTime), typeof(CqlDateTime), "x as CqlDateTime", DisplayName = "identity")]
    [DataRow(typeof(int?), typeof(decimal?), "x as decimal?", DisplayName = "nullable numeric conversion")]
    [DataRow(typeof(IEnumerable<CqlDate>), typeof(CqlDateTime), "x as CqlDateTime", DisplayName = "interface to a class that is not sealed")]
    [DataRow(typeof(CqlDate), typeof(IDisposable), "x as IDisposable", DisplayName = "class that is not sealed to an interface")]
    [DataRow(typeof(object[]), typeof(IList<string>), "x as IList<string>", DisplayName = "array to a collection interface")]
    [DataRow(typeof(Func<IDisposable>), typeof(Func<CqlDateTime>), "x as Func<CqlDateTime>", DisplayName = "delegate variance")]
    [DataRow(typeof(CSharpEmitterTestTuple), typeof(CSharpEmitterTestTupleRenamed), "x as (CqlTupleMetadata, int? C, string D)?", DisplayName = "tuple names")]
    public void Cast_AsOfAValueUpcastToObject_GoesThroughObjectWhereCSharpRequiresIt(Type valueType, Type targetType, string expected)
    {
        // A value upcast to object, as one cast to a choice is, prints as itself, so the 'as'
        // that follows applies to the value's own type. Where C# has no conversion for 'as' from
        // that type (CS0039), the emitter routes the value through object, and only there.
        var x = new CodeLocal(valueType, "x");
        var cast = new CodeCast(new CodeCast(x, typeof(object), CodeCastKind.As), targetType, CodeCastKind.As);

        EmitBody(new CodeLambda([x], cast)).Should().Be($"{{\n    return {expected};\n}}");

        var parameterType = new TypeToCSharpConverter().ToCSharp(valueType);
        var direct = $"x as {new TypeToCSharpConverter().ToCSharp(targetType)}";
        AsCastCompileErrors(parameterType, expected).Should().BeEmpty();
        AsCastCompileErrors(parameterType, direct).Select(error => error.Split(':')[0])
            .Should().Equal(expected == direct ? [] : new[] { "CS0039" });
    }

    private static readonly Lazy<MetadataReference[]> TrustedPlatformAssemblies = new(() =>
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToArray());

    /// <summary>The errors C# reports for <paramref name="expression"/> over a parameter
    /// <c>x</c> of type <paramref name="parameterType"/>, each as its id and message.</summary>
    private static IEnumerable<string> AsCastCompileErrors(string parameterType, string expression)
    {
        var source = $$"""
            using System;
            using System.Collections.Generic;
            using Hl7.Cql.Primitives;
            using Canonical = Hl7.Fhir.Model.Canonical;

            public static class AsCast
            {
                public static object? Evaluate({{parameterType}} x) => {{expression}};
            }
            """;
        var compilation = CSharpCompilation.Create(
            "AsCast",
            [CSharpSyntaxTree.ParseText(source)],
            TrustedPlatformAssemblies.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        return compilation.GetDiagnostics()
                          .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                          .Select(diagnostic => $"{diagnostic.Id}: {diagnostic.GetMessage()}")
                          .ToList();
    }

    [TestMethod]
    public void TypeIs_ValueTypeOperandIsBoxed()
    {
        // C# type patterns cannot target a nullable value type (CS8116) and cannot match a
        // bare value-typed operand without boxing (CS8121); the emitter unwraps int? to int
        // and boxes the operand to satisfy both rules.
        var y = new CodeLocal(typeof(int?), "y");
        var typeIs = new CodeTypeIs(y, typeof(int?));
        var lambda = new CodeLambda([y], typeIs);

        Assert.AreEqual(
            "{\n    bool a_ = ((object)y) is int;\n    return a_;\n}",
            EmitBody(lambda));
    }

    [TestMethod]
    public void TypeIs_TupleTestedType()
    {
        // A tuple-typed operand prints its type pattern in ValueTuple<...> form (C# tuple
        // syntax "(...)" is not legal in an `is` pattern), with the metadata slot as the tuple's
        // first element type -- and is boxed like any other value/tuple-shaped operand.
        var x = new CodeLocal(typeof(CSharpEmitterTestTuple), "x");
        var typeIs = new CodeTypeIs(x, typeof(CSharpEmitterTestTuple));
        var lambda = new CodeLambda([x], typeIs);

        Assert.AreEqual(
            "{\n    bool a_ = ((object)x) is ValueTuple<CqlTupleMetadata, int?, string>;\n    return a_;\n}",
            EmitBody(lambda));
    }

    [TestMethod]
    public void Binary_CoalesceAndNullChecks()
    {
        var x = new CodeLocal(typeof(int?), "x");
        var coalesce = new CodeBinary(CodeBinaryOp.Coalesce, x, new CodeConstant(5, typeof(int)));
        Assert.AreEqual(typeof(int), coalesce.Type);
        Assert.AreEqual(
            "{\n    return x ?? 5;\n}",
            EmitBody(new CodeLambda([x], coalesce)));

        var s = new CodeLocal(typeof(string), "s");
        // A null comparison peephole only fires when the right side actually prints the "null"
        // token, which requires the constant to be typed `object` (typed `string` prints
        // "default" instead -- see Constants_PrintExpectedLiterals).
        var equalNull = new CodeBinary(CodeBinaryOp.Equal, s, new CodeConstant(null, typeof(object)));
        Assert.AreEqual(
            "{\n    return s is null;\n}",
            EmitBody(new CodeLambda([s], equalNull)));

        // #1361 — the old RedundantCastsTransformer's constant coalesce folds, mirrored at
        // print time. Without the first, Message(source, true, ...) emits the invalid C#
        // `true ?? false` (CS0019: ?? needs a nullable left operand).
        var trueCoalesce = new CodeBinary(CodeBinaryOp.Coalesce,
            new CodeConstant(true, typeof(bool?)), new CodeConstant(false, typeof(bool?)));
        Assert.AreEqual( // a (not null) ?? x => a
            "{\n    return true;\n}",
            EmitBody(new CodeLambda([], trueCoalesce)));

        var nullCoalesce = new CodeBinary(CodeBinaryOp.Coalesce,
            new CodeConstant(null, typeof(int?)), new CodeConstant(5, typeof(int?)));
        Assert.AreEqual( // null_constant ?? x => x
            "{\n    return 5;\n}",
            EmitBody(new CodeLambda([], nullCoalesce)));

        var defaultCoalesce = new CodeBinary(CodeBinaryOp.Coalesce,
            new CodeDefault(typeof(int?)), new CodeConstant(5, typeof(int?)));
        Assert.AreEqual( // default ?? x => x
            "{\n    return 5;\n}",
            EmitBody(new CodeLambda([], defaultCoalesce)));

        var n = new CodeLocal(typeof(int), "n");
        var castCoalesce = new CodeBinary(CodeBinaryOp.Coalesce,
            new CodeCast(n, typeof(int?), CodeCastKind.Cast),
            new CodeConstant(5, typeof(int)));
        Assert.AreEqual(
            "{\n    return n;\n}",
            EmitBody(new CodeLambda([n], castCoalesce)));

        var nestedCoalesce = new CodeBinary(CodeBinaryOp.Coalesce,
            new CodeBinary(CodeBinaryOp.Coalesce,
                new CodeConstant(true, typeof(bool?)),
                new CodeInvoke(
                    null,
                    ReflectionUtility.MethodOf(() => CSharpEmitterTestHelpers.IdentityBool(default)),
                    new CodeConstant(false, typeof(bool?)))),
            new CodeConstant(false, typeof(bool?)));
        Assert.AreEqual(
            "{\n    return true;\n}",
            EmitBody(new CodeLambda([], nestedCoalesce)));

        var notEqualNull = new CodeBinary(CodeBinaryOp.NotEqual, s, new CodeConstant(null, typeof(object)));
        Assert.AreEqual(
            "{\n    return s is not null;\n}",
            EmitBody(new CodeLambda([s], notEqualNull)));
    }

    /// <summary>
    /// <c>Coalesce(x, 15, y)</c>: C# types <c>x ?? 15</c> as <c>int</c>, so printing the remaining <c>?? y</c> would
    /// not compile (CS0019). The chain can never be null past the literal, so the emitter stops there, however many
    /// operands follow.
    /// </summary>
    [TestMethod]
    public void Coalesce_ChainPastAValueTypeLiteral_StopsAtTheLiteral()
    {
        var x = new CodeLocal(typeof(int?), "x");
        var y = new CodeLocal(typeof(int?), "y");
        var z = new CodeLocal(typeof(int?), "z");
        var fifteen = new CodeConstant(15, typeof(int?));

        var threeOperands = new CodeBinary(CodeBinaryOp.Coalesce, new CodeBinary(CodeBinaryOp.Coalesce, x, fifteen), y);
        var fourOperands = new CodeBinary(CodeBinaryOp.Coalesce, threeOperands, z);

        foreach (var coalesce in new[] { threeOperands, fourOperands })
        {
            var emitted = EmitBody(new CodeLambda([x, y, z], coalesce));
            Assert.AreEqual("{\n    return x ?? 15;\n}", emitted);
            AssertCompiles(emitted, "int? x, int? y, int? z", "int?");
        }
    }

    /// <summary>
    /// <c>IsNull(Coalesce(x, 15))</c> is always false; printing <c>(x ?? 15) is null</c> would not compile (CS0037),
    /// because C# types the coalesce as <c>int</c>.
    /// </summary>
    [TestMethod]
    public void IsNull_OfACoalesceEndingInAValueTypeLiteral_IsFalse()
    {
        var x = new CodeLocal(typeof(int?), "x");
        var coalesce = new CodeBinary(CodeBinaryOp.Coalesce, x, new CodeConstant(15, typeof(int?)));
        var isNull = new CodeBinary(CodeBinaryOp.Equal, coalesce, new CodeConstant(null, typeof(int?)));

        var emitted = EmitBody(new CodeLambda([x], isNull));

        Assert.AreEqual("{\n    return false;\n}", emitted);
        AssertCompiles(emitted, "int? x", "bool");
    }

    /// <summary>
    /// <c>IsNull(Coalesce(s?.Length, 15))</c>: the coalesce reads more than locals and literals, so it is evaluated
    /// and no local is left unused. The cast makes the null check legal, because C# types the coalesce as
    /// <c>int</c>.
    /// </summary>
    [TestMethod]
    public void IsNull_OfACoalesceOverAHoistedOperand_EvaluatesTheCoalesce()
    {
        var s = new CodeLocal(typeof(string), "s");
        var length = new CodeProperty(s, ReflectionUtility.PropertyOf(() => default(string)!.Length), nullConditional: true);
        var coalesce = new CodeBinary(CodeBinaryOp.Coalesce, length, new CodeConstant(15, typeof(int?)));
        var isNull = new CodeBinary(CodeBinaryOp.Equal, coalesce, new CodeConstant(null, typeof(int?)));

        var emitted = EmitBody(new CodeLambda([s], isNull));

        Assert.AreEqual("{\n    int? a_ = s?.Length;\n    return ((int?)(a_ ?? 15)) is null;\n}", emitted);
        AssertCompiles(emitted, "string s", "bool");
    }

    /// <summary>
    /// <c>IsNull(if false then y else 5)</c>, as <c>Message(5, false, …)</c> compiles: the conditional folds to the
    /// literal <c>5</c>, so the null check is false, not the uncompilable <c>5 is null</c> (CS0037). A conditional
    /// that folds to a null literal is null.
    /// </summary>
    [TestMethod]
    [DataRow(5, "false")]
    [DataRow(null, "true")]
    public void IsNull_OfAConditionalWithAConstantTest_ChecksTheBranchItFoldsTo(int? folded, string expected)
    {
        var y = new CodeLocal(typeof(int?), "y");
        var conditional = new CodeConditional(
            new CodeConstant(false, typeof(bool)), y, new CodeConstant(folded, typeof(int?)), typeof(int?));
        var isNull = new CodeBinary(CodeBinaryOp.Equal, conditional, new CodeConstant(null, typeof(int?)));

        var emitted = EmitBody(new CodeLambda([y], isNull));

        Assert.AreEqual($"{{\n    return {expected};\n}}", emitted);
        AssertCompiles(emitted, "int? y", "bool");
    }

    /// <summary>
    /// A null <c>int?</c> in the two forms the code builder gives it, both of which print as a bare
    /// <c>default</c>: the constant itself, and an <c>as</c> cast of a null constant.
    /// </summary>
    private static CodeExpression[] NullIntegers() =>
    [
        new CodeConstant(null, typeof(int?)),
        new CodeCast(new CodeConstant(null, typeof(object)), typeof(int?), CodeCastKind.As),
    ];

    /// <summary>
    /// <c>if c then 43 else null</c>: beside the <c>int</c> literal a bare <c>default</c> would be
    /// <c>default(int)</c>, so the conditional would give 0 where CQL gives null.
    /// </summary>
    [TestMethod]
    public void Conditional_NullBranchBesideAValueTypeLiteral_PrintsATypedDefault()
    {
        foreach (var @null in NullIntegers())
        {
            var c = new CodeLocal(typeof(bool), "c");
            var fortyThree = new CodeConstant(43, typeof(int?));

            var nullInElse = EmitBody(new CodeLambda([c], new CodeConditional(c, fortyThree, @null, typeof(int?))));
            Assert.AreEqual("{\n    return (c\n        ? 43\n        : default(int?));\n}", nullInElse);
            Assert.AreEqual(43, Evaluate(nullInElse, "bool c", "int?", true));
            Assert.IsNull(Evaluate(nullInElse, "bool c", "int?", false));

            var nullInThen = EmitBody(new CodeLambda([c], new CodeConditional(c, @null, fortyThree, typeof(int?))));
            Assert.AreEqual("{\n    return (c\n        ? default(int?)\n        : 43);\n}", nullInThen);
            Assert.IsNull(Evaluate(nullInThen, "bool c", "int?", true));
            Assert.AreEqual(43, Evaluate(nullInThen, "bool c", "int?", false));
        }
    }

    /// <summary>
    /// <c>Coalesce(x, if c then 43 else null)</c>: the conditional is an operand, so no type the context expects
    /// reaches its branches.
    /// </summary>
    [TestMethod]
    public void Conditional_NullBranchBesideAValueTypeLiteral_InACoalesce_IsNull()
    {
        foreach (var @null in NullIntegers())
        {
            var x = new CodeLocal(typeof(int?), "x");
            var c = new CodeLocal(typeof(bool), "c");
            var conditional = new CodeConditional(c, new CodeConstant(43, typeof(int?)), @null, typeof(int?));

            var emitted = EmitBody(new CodeLambda([x, c], new CodeBinary(CodeBinaryOp.Coalesce, x, conditional)));

            Assert.AreEqual("{\n    return x ?? (c\n        ? 43\n        : default(int?));\n}", emitted);
            Assert.IsNull(Evaluate(emitted, "int? x, bool c", "int?", null, false));
            Assert.AreEqual(43, Evaluate(emitted, "int? x, bool c", "int?", null, true));
            Assert.AreEqual(7, Evaluate(emitted, "int? x, bool c", "int?", 7, false));
        }
    }

    /// <summary>
    /// <c>(if c then 43 else null) is null</c>: the typed <c>default</c> gives the conditional its nullable type, so
    /// the null check needs no cast.
    /// </summary>
    [TestMethod]
    public void IsNull_OfAConditionalWithANullBranchBesideAValueTypeLiteral_ChecksTheConditional()
    {
        foreach (var @null in NullIntegers())
        {
            var c = new CodeLocal(typeof(bool), "c");
            var conditional = new CodeConditional(c, new CodeConstant(43, typeof(int?)), @null, typeof(int?));
            var isNull = new CodeBinary(CodeBinaryOp.Equal, conditional, new CodeConstant(null, typeof(int?)));

            var emitted = EmitBody(new CodeLambda([c], isNull));

            Assert.AreEqual("{\n    return (c\n        ? 43\n        : default(int?)) is null;\n}", emitted);
            Assert.AreEqual(false, Evaluate(emitted, "bool c", "bool", true));
            Assert.AreEqual(true, Evaluate(emitted, "bool c", "bool", false));
        }
    }

    /// <summary>
    /// <c>Coalesce(x, null)</c>: C# types <c>x ?? default</c> as <c>int</c>, with 0 for a null <c>x</c>.
    /// </summary>
    [TestMethod]
    public void Coalesce_NullRightOperandOfAValueType_PrintsATypedDefault()
    {
        foreach (var @null in NullIntegers())
        {
            var x = new CodeLocal(typeof(int?), "x");

            var emitted = EmitBody(new CodeLambda([x], new CodeBinary(CodeBinaryOp.Coalesce, x, @null)));

            Assert.AreEqual("{\n    return x ?? default(int?);\n}", emitted);
            Assert.IsNull(Evaluate(emitted, "int? x", "int?", [null]));
            Assert.AreEqual(7, Evaluate(emitted, "int? x", "int?", 7));
        }
    }

    /// <summary>
    /// A type switch whose arm is null beside a no-match value of a value-type literal, as one arm and as several.
    /// </summary>
    [TestMethod]
    public void TypeSwitch_NullArmBesideAValueTypeLiteral_PrintsATypedDefault()
    {
        foreach (var @null in NullIntegers())
        {
            var o = new CodeLocal(typeof(object), "o");
            var fortyThree = new CodeConstant(43, typeof(int?));

            var oneArm = EmitBody(new CodeLambda([o], new CodeTypeSwitch(
                o,
                [new CodeTypeSwitchArm(new CodeLocal(typeof(string), isNotNull: true), @null)],
                fortyThree,
                typeof(int?))));
            Assert.AreEqual("{\n    return o is string a_ ? default(int?) : 43;\n}", oneArm);
            Assert.IsNull(Evaluate(oneArm, "object o", "int?", "text"));
            Assert.AreEqual(43, Evaluate(oneArm, "object o", "int?", 1));

            var twoArms = EmitBody(new CodeLambda([o], new CodeTypeSwitch(
                o,
                [
                    new CodeTypeSwitchArm(new CodeLocal(typeof(string), isNotNull: true), @null),
                    new CodeTypeSwitchArm(new CodeLocal(typeof(Version), isNotNull: true), fortyThree),
                ],
                fortyThree,
                typeof(int?))));
            Assert.AreEqual(
                "{\n    return o switch\n    {\n        string a_ => default(int?),\n        Version b_ => 43,\n        _ => 43,\n    };\n}",
                twoArms);
            Assert.IsNull(Evaluate(twoArms, "object o", "int?", "text"));
            Assert.AreEqual(43, Evaluate(twoArms, "object o", "int?", 1));
        }
    }

    /// <summary>
    /// A null of a reference type stays a bare <c>default</c>: it is null whatever type its sibling gives it.
    /// </summary>
    [TestMethod]
    public void Conditional_NullBranchOfAReferenceType_PrintsABareDefault()
    {
        var c = new CodeLocal(typeof(bool), "c");
        var conditional = new CodeConditional(
            c, new CodeConstant("a", typeof(string)), new CodeConstant(null, typeof(string)), typeof(string));

        var emitted = EmitBody(new CodeLambda([c], conditional));

        Assert.AreEqual("{\n    return (c\n        ? \"a\"\n        : default);\n}", emitted);
        Assert.IsNull(Evaluate(emitted, "bool c", "string", false));
    }

    /// <summary>
    /// A null <c>int?</c> upcast to object, as a branch of a conditional over a choice type is. A cast of the null
    /// constant prints as a null of the cast's type, <c>null</c>; over the <c>as</c> cast, the cast to object
    /// prints nothing, so the branch prints as the null <c>int?</c> beneath it.
    /// </summary>
    [TestMethod]
    [DataRow(0, "null")]
    [DataRow(1, "default(int?)")]
    public void Conditional_NullBranchCastToObjectBesideAValueTypeLiteral_IsNull(int form, string printed)
    {
        var @null = NullIntegers()[form];
        var c = new CodeLocal(typeof(bool), "c");
        var conditional = new CodeConditional(
            c,
            new CodeCast(new CodeConstant(43, typeof(int?)), typeof(object), CodeCastKind.Cast),
            new CodeCast(@null, typeof(object), CodeCastKind.Cast),
            typeof(object));

        var emitted = EmitBody(new CodeLambda([c], conditional));

        Assert.AreEqual($"{{\n    return (c\n        ? 43\n        : {printed});\n}}", emitted);
        Assert.AreEqual(43, Evaluate(emitted, "bool c", "object", true));
        Assert.IsNull(Evaluate(emitted, "bool c", "object", false));
    }

    /// <summary>
    /// <c>(if c then (if true then 2 else null) else 1) is null</c>: the inner conditional folds to the literal
    /// <c>2</c>, so the outer one is a conditional of two <c>int</c> literals and needs the cast to be checked for
    /// null (CS0037).
    /// </summary>
    [TestMethod]
    public void IsNull_OfAConditionalWhoseBranchFoldsToAValueTypeLiteral_CastsTheConditional()
    {
        var c = new CodeLocal(typeof(bool), "c");
        var folds = new CodeConditional(
            new CodeConstant(true, typeof(bool)),
            new CodeConstant(2, typeof(int?)),
            new CodeConstant(null, typeof(int?)),
            typeof(int?));
        var conditional = new CodeConditional(c, folds, new CodeConstant(1, typeof(int?)), typeof(int?));
        var isNull = new CodeBinary(CodeBinaryOp.Equal, conditional, new CodeConstant(null, typeof(int?)));

        var emitted = EmitBody(new CodeLambda([c], isNull));

        Assert.AreEqual("{\n    return ((int?)(c\n        ? 2\n        : 1)) is null;\n}", emitted);
        Assert.AreEqual(false, Evaluate(emitted, "bool c", "bool", true));
    }

    /// <summary>
    /// A CQL tuple type prints as a nullable value tuple, so C# types <c>t ?? default</c> as the tuple itself, with
    /// a tuple of defaults for a null <c>t</c>.
    /// </summary>
    [TestMethod]
    public void Coalesce_NullRightOperandOfATupleType_PrintsATypedDefault()
    {
        var t = new CodeLocal(typeof(CSharpEmitterTestTuple), "t");
        var coalesce = new CodeBinary(CodeBinaryOp.Coalesce, t, new CodeConstant(null, typeof(CSharpEmitterTestTuple)));

        var emitted = EmitBody(new CodeLambda([t], coalesce));

        Assert.AreEqual("{\n    return t ?? default((CqlTupleMetadata, int? A, string B)?);\n}", emitted);
        Assert.IsNull(Evaluate(emitted, "(CqlTupleMetadata, int? A, string B)? t", "(CqlTupleMetadata, int? A, string B)?", [null]));
    }

    /// <summary>
    /// A constant holding the default value of a struct prints as <c>default</c> too, and is that value, not
    /// null: beside a nullable operand a bare <c>default</c> would be null.
    /// </summary>
    [TestMethod]
    [DataRow(typeof(DateTime?), "DateTime?")]
    [DataRow(typeof(DateTime), "DateTime")]
    public void Conditional_DefaultStructValueBranch_PrintsADefaultOfTheStruct(Type type, string typeName)
    {
        var c = new CodeLocal(typeof(bool), "c");
        var d = new CodeLocal(type, "d");
        var conditional = new CodeConditional(c, d, new CodeConstant(default(DateTime), type), type);

        var emitted = EmitBody(new CodeLambda([c, d], conditional));

        Assert.AreEqual("{\n    return (c\n        ? d\n        : default(DateTime));\n}", emitted);
        Assert.AreEqual(default(DateTime), Evaluate(emitted, $"bool c, {typeName} d", typeName, false, DateTime.UnixEpoch));
    }

    /// <summary>
    /// <c>if c then 43 else Coalesce(null, null)</c>: a coalesce with a null on the left prints as its right
    /// operand alone, here a bare <c>default</c>.
    /// </summary>
    [TestMethod]
    public void Conditional_BranchIsACoalesceThatPrintsAsItsNullRightOperand_PrintsATypedDefault()
    {
        foreach (var @null in NullIntegers())
        {
            foreach (var left in new CodeExpression[] { new CodeConstant(null, typeof(int?)), new CodeDefault(typeof(int?)) })
            {
                var c = new CodeLocal(typeof(bool), "c");
                var x = new CodeLocal(typeof(int?), "x");
                var coalesce = new CodeBinary(CodeBinaryOp.Coalesce, left, @null);

                var branch = EmitBody(new CodeLambda([c], new CodeConditional(
                    c, new CodeConstant(43, typeof(int?)), coalesce, typeof(int?))));
                Assert.AreEqual("{\n    return (c\n        ? 43\n        : default(int?));\n}", branch);
                Assert.IsNull(Evaluate(branch, "bool c", "int?", false));

                var rightOperand = EmitBody(new CodeLambda([x], new CodeBinary(CodeBinaryOp.Coalesce, x, coalesce)));
                Assert.AreEqual("{\n    return x ?? default(int?);\n}", rightOperand);
                Assert.IsNull(Evaluate(rightOperand, "int? x", "int?", [null]));
            }
        }
    }

    /// <summary>
    /// Compiles an emitted body as a method and calls it, so a test checks what the C# evaluates to as well as its
    /// text.
    /// </summary>
    private static object? Evaluate(string body, string parameters, string returnType, params object?[] arguments)
    {
        var source = $"using System; using Hl7.Cql.Primitives; public static class EmittedBody {{ public static {returnType} Evaluate({parameters}) {body} }}";
        var compilation = CSharpCompilation.Create(
            "EmittedBody",
            [CSharpSyntaxTree.ParseText(source)],
            TrustedPlatformAssemblies.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using var assembly = new MemoryStream();
        compilation.Emit(assembly)
                   .Diagnostics
                   .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                   .Select(diagnostic => $"{diagnostic.Id}: {diagnostic.GetMessage()}")
                   .Should().BeEmpty();

        return Assembly.Load(assembly.ToArray())
                       .GetType("EmittedBody", throwOnError: true)!
                       .GetMethod("Evaluate")!
                       .Invoke(null, arguments);
    }

    /// <summary>Compiles an emitted body as a method, so a test checks the C# is valid as well as its text.</summary>
    private static void AssertCompiles(string body, string parameters, string returnType)
    {
        var source = $"public static class EmittedBody {{ public static {returnType} Evaluate({parameters}) {body} }}";
        var compilation = CSharpCompilation.Create(
            "EmittedBody",
            [CSharpSyntaxTree.ParseText(source)],
            TrustedPlatformAssemblies.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        compilation.GetDiagnostics()
                   .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                   .Select(diagnostic => $"{diagnostic.Id}: {diagnostic.GetMessage()}")
                   .Should().BeEmpty();
    }

    [TestMethod]
    public void Binary_RightOperandNeverParenthesized()
    {
        // LambdaDefinitionWriter.BuildBinaryExpression parenthesizes ONLY the left operand
        // ("leftCode = leftCode.ParenthesizeIfNeeded();") -- rightCode is used verbatim,
        // however it printed, e.g. an "as" cast: "g ?? h as string", never
        // "g ?? (h as string)". Found via the HEDIS 2025 corpus (Claims/ExplanationOfBenefits'
        // "g_ ?? h_ as IEnumerable<CodeableConcept>").
        var g = new CodeLocal(typeof(string), "g");
        var h = new CodeLocal(typeof(object), "h");
        var coalesceWithAsRight = new CodeBinary(CodeBinaryOp.Coalesce, g, new CodeCast(h, typeof(string), CodeCastKind.As));

        Assert.AreEqual(
            "{\n    return g ?? h as string;\n}",
            EmitBody(new CodeLambda([g, h], coalesceWithAsRight)));
    }

    [TestMethod]
    public void ObjectCreation_NewAndMemberInit()
    {
        var listCtor = ReflectionUtility.ConstructorOf(() => new List<int>(default(int)));
        var @new = new CodeNew(listCtor, new CodeConstant(4, typeof(int)));
        Assert.AreEqual(
            "{\n    return new List<int>(4);\n}",
            EmitBody(new CodeLambda([], @new)));

        var widgetCtor = ReflectionUtility.ConstructorOf(() => new CSharpEmitterTestWidget());
        var widgetNew = new CodeNew(widgetCtor);
        var countProperty = ReflectionUtility.PropertyOf(() => default(CSharpEmitterTestWidget)!.Count);
        var memberInit = new CodeMemberInit(widgetNew, [(countProperty, new CodeConstant(7, typeof(int)))]);
        // LambdaDefinitionWriter.BuildMemberInitExpression prints a multi-line block: "new
        // Type" (no parens — that form is never routed through BuildNewExpression/PrintNew),
        // "{" on its own line, one "Member = value," per indented line (trailing comma even on
        // the last binding), closing "}" back at the original indent (see PrintMemberInit in
        // CSharpEmitter.Print.cs). This replaced an earlier single-line "new Type() { ... }"
        // rendering that never matched the old pipeline (found via the HEDIS 2025 corpus —
        // ResultParameters/HFS_Elements construct a FHIR Parameters resource this way).
        Assert.AreEqual(
            "{\n    CSharpEmitterTestWidget a_ = new CSharpEmitterTestWidget\n    {\n        Count = 7,\n    };\n    return a_;\n}",
            EmitBody(new CodeLambda([], memberInit)));
    }

    [TestMethod]
    public void ObjectCreation_NewArrayAndNewArrayBounds()
    {
        // Arrays print as multi-line collection expressions with trailing commas, matching
        // the old writer's array format (see CSharpEmitter.Print.cs PrintNewArray).
        var newArray = new CodeNewArray(typeof(int), new CodeConstant(1, typeof(int)), new CodeConstant(2, typeof(int)));
        Assert.AreEqual(
            "{\n    int[] a_ = [\n        1,\n        2,\n    ];\n    return a_;\n}",
            EmitBody(new CodeLambda([], newArray)));

        // LambdaDefinitionWriter.BuildNewArrayExpression: "case ExpressionType.NewArrayBounds:
        // return "[]";" — unconditional, regardless of the bounds value; the old builder only
        // ever constructs this node with a literal zero bound (empty untyped/typed lists), so
        // it never had to print anything else. Found via the HEDIS 2025 corpus (many libraries
        // build an empty typed array this way, e.g. "Immunization[] k_ = [];").
        var newArrayBounds = new CodeNewArrayBounds(typeof(string), new CodeConstant(0, typeof(int)));
        Assert.AreEqual(
            "{\n    string[] a_ = [];\n    return a_;\n}",
            EmitBody(new CodeLambda([], newArrayBounds)));

        // A non-zero length has no print form (no builder path produces one); the emitter
        // fails loudly rather than silently printing an empty collection expression.
        var nonZeroBounds = new CodeNewArrayBounds(typeof(string), new CodeConstant(3, typeof(int)));
        Assert.ThrowsException<NotSupportedException>(() => EmitBody(new CodeLambda([], nonZeroBounds)));
    }

    [TestMethod]
    public void TupleInit_PrintsValueTupleLiteralWithMetadataField()
    {
        var tupleType = typeof(CSharpEmitterTestTuple);
        var tupleInit = new CodeTupleInit(tupleType,
            [("A", new CodeConstant(1, typeof(int?))), ("B", new CodeConstant("x", typeof(string)))]);
        var lambda = new CodeLambda([], tupleInit);

        Assert.AreEqual(
            "{\n    (CqlTupleMetadata, int? A, string B)? a_ = (CqlTupleMetadata_TEST, 1, \"x\");\n    return a_;\n}",
            EmitBody(lambda));
    }

    [TestMethod]
    public void TupleInit_ElementsOutOfCanonicalOrder_PrintInDeclaredPropertyOrder()
    {
        // #1362: values are looked up by name and emitted in the tuple type's declared
        // property order (A, B) regardless of the stored (CQL-authored) order — the
        // positional value-tuple literal would otherwise silently transpose same-typed
        // fields. Mirrors the old writer's BuildMemberInitTupleExpression.
        var tupleType = typeof(CSharpEmitterTestTuple);
        var tupleInit = new CodeTupleInit(tupleType,
            [("B", new CodeConstant("x", typeof(string))), ("A", new CodeConstant(1, typeof(int?)))]);

        Assert.AreEqual(
            "{\n    (CqlTupleMetadata, int? A, string B)? a_ = (CqlTupleMetadata_TEST, 1, \"x\");\n    return a_;\n}",
            EmitBody(new CodeLambda([], tupleInit)));
    }

    [TestMethod]
    public void TupleInit_UnboundElement_PrintsDefault()
    {
        // Properties without a binding print "default", exactly like the old
        // BuildMemberInitTupleExpression's GetValueOrDefault fallback.
        var tupleType = typeof(CSharpEmitterTestTuple);
        var tupleInit = new CodeTupleInit(tupleType, [("B", new CodeConstant("x", typeof(string)))]);

        Assert.AreEqual(
            "{\n    (CqlTupleMetadata, int? A, string B)? a_ = (CqlTupleMetadata_TEST, default, \"x\");\n    return a_;\n}",
            EmitBody(new CodeLambda([], tupleInit)));
    }

    [TestMethod]
    public void Conditional_ConstantTest_FoldsToSurvivingBranch()
    {
        // if(true, A, B) => A / if(false, A, B) => B — the old RedundantCastsTransformer's
        // VisitConditional fold (#1361). The discarded branch would hoist a call; folding
        // before dispatch means no statement is ever emitted for it.
        var discarded = new CodeInvoke(null, MathAbsInt, new CodeConstant(-5, typeof(int)));
        var foldTrue = new CodeConditional(
            new CodeConstant(true, typeof(bool)), new CodeConstant(1, typeof(int)), discarded, typeof(int));
        Assert.AreEqual("{\n    return 1;\n}", EmitBody(new CodeLambda([], foldTrue)));

        var foldFalse = new CodeConditional(
            new CodeConstant(false, typeof(bool)), discarded, new CodeConstant(2, typeof(int)), typeof(int));
        Assert.AreEqual("{\n    return 2;\n}", EmitBody(new CodeLambda([], foldFalse)));
    }

    [TestMethod]
    public void Conditional_CoalescedConstantTest_FoldsToSurvivingBranch()
    {
        // The old RedundantCastsTransformer.VisitConditional ran Visit(node.Test) BEFORE
        // matching it against a bool constant, so its own bottom-up VisitBinary coalesce fold
        // ("a (not null) ?? x => a") had already reduced Coalesce(Constant(true), false) to
        // Constant(true) — the shape the builder's If() produces for CQL's
        // "if true then ... else null" idiom (test coalesced via .Coalesce()). Mirrored by
        // TryFoldTestToBoolConstant in CSharpEmitter.Print.cs; found via the HEDIS 2025
        // corpus (CQL_Common's Error/Warning function bodies).
        var discarded = new CodeInvoke(null, MathAbsInt, new CodeConstant(-5, typeof(int)));
        var coalescedTest = new CodeBinary(CodeBinaryOp.Coalesce,
            new CodeConstant(true, typeof(bool?)), new CodeConstant(false, typeof(bool)));
        var kept = new CodeInvoke(null, MathAbsInt, new CodeConstant(-7, typeof(int)));
        var conditional = new CodeConditional(coalescedTest, kept, discarded, typeof(int));

        Assert.AreEqual(
            "{\n    int a_ = Math.Abs(-7);\n    return a_;\n}",
            EmitBody(new CodeLambda([], conditional)));
    }

    [TestMethod]
    public void DefinitionCall_LocalAndForeign()
    {
        var localCall = new CodeDefinitionCall(
            "MyLib", "1.0.0", "Foo", isLocalLibrary: true, [CodeContextParameter.Instance], typeof(int?));
        Assert.AreEqual(
            "{\n    int? a_ = this.Foo(context);\n    return a_;\n}",
            EmitBody(new CodeLambda([], localCall)));

        var innerArgument = new CodeInvoke(null, MathAbsInt, new CodeConstant(-3, typeof(int)));
        var foreignCall = new CodeDefinitionCall(
            "FHIRHelpers", "4.0.1", "ToCode", isLocalLibrary: false,
            [CodeContextParameter.Instance, innerArgument], typeof(string));
        Assert.AreEqual(
            "{\n    int a_ = Math.Abs(-3);\n    string b_ = FHIRHelpers_4_0_1.Instance.ToCode(context, a_);\n    return b_;\n}",
            EmitBody(new CodeLambda([], foreignCall)));
    }

    [TestMethod]
    public void Invoke_NullConditional_PrintsQuestionDot_AndWrapsValueReturnType()
    {
        var indexOf = ReflectionUtility.MethodOf(() => default(string)!.IndexOf(default(char)));
        var s = new CodeLocal(typeof(string), "s");
        var call = new CodeInvoke(s, indexOf, nullConditional: true, new CodeConstant('x', typeof(char)));

        // x?.Method() yields null when x is null, so the value return type is lifted to int?.
        Assert.AreEqual(typeof(int?), call.Type);
        Assert.AreEqual(
            "{\n    int? a_ = s?.IndexOf('x');\n    return a_;\n}",
            EmitBody(new CodeLambda([s], call)));

        // A null-conditional call without a receiver is rejected at construction.
        Assert.ThrowsException<ArgumentException>(() =>
            new CodeInvoke(null, MathAbsInt, nullConditional: true, new CodeConstant(1, typeof(int))));
    }

    [TestMethod]
    public void NameHints_HonoredVerbatim_KeywordsFallBackToGeneratedNames()
    {
        // Hints print VERBATIM, duplicates included — the old pipeline never renamed lambda
        // parameters (RenameVariablesVisitor only named unnamed block variables; the writer
        // printed p.Name as-is), so a repeated alias prints repeated (the pre-existing #1343
        // shape) and a nested lambda's alias shadows an ancestor's verbatim (HEDIS
        // PCR_Details' "stay"). Test updated when an earlier, stricter lineage-reservation
        // rule was removed for byte parity — see AllocateName in CSharpEmitter.Scope.cs.
        // The keyword fallback is a deliberate deviation from old (old printed an @-escaped
        // declaration but unescaped references, i.e. non-compiling; ledger note).
        var keyword = new CodeLocal(typeof(int), "class");
        var x1 = new CodeLocal(typeof(int), "x");
        var x2 = new CodeLocal(typeof(int), "x");
        var lambda = new CodeLambda([keyword, x1, x2], x2);

        var emitter = CreateEmitter();
        var body = emitter.EmitBodyBlock(lambda).Replace("\r\n", "\n");
        var names = emitter.GetParameterNames(lambda);

        Assert.AreNotEqual("class", names[0]);
        Assert.AreEqual("x", names[1]);
        Assert.AreEqual("x", names[2]);
        Assert.AreEqual("{\n    return x;\n}", body);
    }

    [TestMethod]
    public void NameHints_NestedLambdaReusesAncestorHintVerbatim()
    {
        // A nested lambda whose parameter carries the SAME CQL alias as an enclosing lambda's
        // parameter prints it verbatim, shadowing the ancestor — the old pipeline never
        // renamed parameters, so HEDIS PCR_Details' Select over "stay" tuples inside a
        // "stay" lambda prints both as "stay". (See AllocateName in CSharpEmitter.Scope.cs.)
        var applyFunc = ReflectionUtility.MethodOf(() => CSharpEmitterTestHelpers.ApplyFunc(default!, default));
        var outer = new CodeLocal(typeof(int), "stay");
        var inner = new CodeLocal(typeof(int), "stay");
        var innerLambda = new CodeLambda([inner], new CodeCast(inner, typeof(int?), CodeCastKind.Cast));
        var call = new CodeInvoke(null, applyFunc, innerLambda, outer);
        var lambda = new CodeLambda([outer], call);

        var expected =
            "{\n" +
            "    int? a_(int stay) => (int?)stay;\n" +
            "    int? b_ = CSharpEmitterTestHelpers.ApplyFunc(a_, stay);\n" +
            "    return b_;\n" +
            "}";
        Assert.AreEqual(expected, EmitBody(lambda));
    }

    [TestMethod]
    public void Constant_BoxedDefaultStructValue_PrintsDefault()
    {
        // default(DateTime) has no C# literal; boxed default struct values print as
        // "default", exactly like the previous pipeline's IsObjectNullOrDefault handling.
        var constant = new CodeConstant(default(DateTime), typeof(object));

        Assert.AreEqual(
            "{\n    return default;\n}",
            EmitBody(new CodeLambda([], constant)));
    }

    [TestMethod]
    public void Validation_ConstructorsThrowOnInvalidInput()
    {
        // CodeInvoke: argument count must match the method's parameter count.
        Assert.ThrowsException<ArgumentException>(() =>
            new CodeInvoke(null, MathAbsInt, new CodeConstant(1, typeof(int)), new CodeConstant(2, typeof(int))));

        // CodeCast: no C# conversion exists between bool and decimal (and neither side is
        // `object`, which would otherwise defer the check to print time).
        Assert.ThrowsException<ArgumentException>(() =>
            new CodeCast(new CodeLocal(typeof(bool?), "b"), typeof(decimal?), CodeCastKind.Cast));

        // CodeConditional: the test must already be plain bool (CQL's three-valued logic must be
        // coerced before reaching the IR), not bool?, int, or anything else.
        Assert.ThrowsException<ArgumentException>(() =>
            new CodeConditional(new CodeConstant(1, typeof(int)), new CodeConstant(1, typeof(int)), new CodeConstant(2, typeof(int)), typeof(int)));

        // CodeConstant: a null value requires a type that can hold null.
        Assert.ThrowsException<ArgumentException>(() =>
            new CodeConstant(null, typeof(int)));
    }
}
