/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Builtin;
using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Test;

/// <summary>
/// A call the translator cannot build, because it names a function without calling it, passes a system function
/// too few or too many arguments, or passes a precision that is not one, gives a located error, not an exception.
/// </summary>
[TestClass]
public class CallArityTest
{
    private const string LibraryA = """
        library A version '1.0.0'

        define function F(x Integer): x
        define function G(x Integer): x
        define function G(x String): x
        """;

    private static CqlToolkit Toolkit()
    {
        var toolkit = new CqlToolkit(config: CqlToolkitConfig.Default);
        toolkit.MakeLibrary(LibraryA);
        return toolkit;
    }

    private static string Caller(string definition) => $"""
        library Caller version '1.0.0'

        include A version '1.0.0'

        define function H(x Integer): x

        {definition}
        """;

    // Translates the definition and returns the expression of "ref", checking that every error has a position.
    private static Expression Translate(string definition, params string[] expectedErrors)
    {
        var library = Toolkit().MakeLibrary(Caller(definition), expectedErrors);
        library.GetErrors().Where(error => !error.startLineSpecified).Should().BeEmpty();
        return library.statements.Single(d => d.name == "ref").expression;
    }

    [DataTestMethod]
    [DataRow("define ref: A.F", "Could not resolve identifier F in library A.")]
    [DataRow("define ref: A.G", "Could not resolve identifier G in library A.")]
    [DataRow("define ref: H", "Could not resolve identifier H in the current library.")]
    [DataRow("define ref: Log", "Could not resolve identifier Log in the current library.")]
    [DataRow("define ref: Abs", "Could not resolve identifier Abs in the current library.")]
    [DataRow("define ref: from A.F X return X", "Could not resolve identifier F in library A.")]
    public void A_Function_Named_Without_A_Call_Is_Not_Resolved(string definition, string error)
    {
        Translate(definition, error);
    }

    [DataTestMethod]
    [DataRow("Log(1.0)", "Log", "Decimal")]
    [DataRow("Log(1.0, 2.0, 3.0)", "Log", "Decimal, Decimal, Decimal")]
    [DataRow("Concatenate('a')", "Concatenate", "String")]
    [DataRow("Overlaps(Interval[1, 2])", "Overlaps", "Interval<Integer>")]
    [DataRow("Starts(Interval[1, 2])", "Starts", "Interval<Integer>")]
    [DataRow("SameAs(@2020)", "SameAs", "Date")]
    [DataRow("Combine()", "Combine", "")]
    [DataRow("Message(1)", "Message", "Integer")]
    [DataRow("Flatten()", "Flatten", "")]
    public void A_System_Function_Called_With_The_Wrong_Number_Of_Arguments_Is_Not_Resolved(string call, string name, string signature)
    {
        var expression = Translate($"define ref: {call}", $"Could not resolve call to {name}({signature}).");

        expression.Should().BeOfType<FunctionRef>().Which.name.Should().Be(name);
        expression.resultTypeSpecifier.Should().Be(SystemTypes.AnyType);
    }

    /// <summary>
    /// An <c>AgeIn…</c> operator is the <c>CalculateAgeIn…</c> operator on the patient's birth date, but the error names
    /// the call as the author wrote it. It is the only error, also where there is no patient to read the birth date of.
    /// </summary>
    [DataTestMethod]
    [DataRow("AgeInHoursAt()", "AgeInHoursAt()")]
    [DataRow("AgeInHoursAt(Now(), Now())", "AgeInHoursAt(DateTime, DateTime)")]
    [DataRow("AgeInHoursAt('a')", "AgeInHoursAt(String)")]
    [DataRow("AgeInYears(1)", "AgeInYears(Integer)")]
    [DataRow("1.AgeInYears()", "AgeInYears(Integer)")]
    public void An_AgeIn_Operator_Called_With_The_Wrong_Arguments_Is_Not_Resolved(string call, string reported)
    {
        foreach (var context in new[] { "using FHIR version '4.0.1' context Patient", "" })
        {
            var library = new CqlToolkit(config: CqlToolkitConfig.Default).MakeLibrary($"""
                library Caller version '1.0.0'

                {context}

                define ref: {call}
                """, $"Could not resolve call to {reported}.");
            library.GetErrors().Should().ContainSingle().Which.startLineSpecified.Should().BeTrue();

            var expression = library.statements.Single(d => d.name == "ref").expression;
            expression.resultTypeSpecifier.Should().Be(SystemTypes.AnyType);
        }
    }

    /// <summary>
    /// A call to a system function that fails gives one error, in function and in method syntax, with any number of
    /// arguments and whether or not they fit. A call that translates gives none. The arguments themselves are without
    /// errors.
    /// </summary>
    [DataTestMethod]
    [DataRow("")]
    [DataRow("using FHIR version '4.0.1' context Patient")]
    public void Every_Failing_Call_To_A_System_Function_Gives_One_Error(string context)
    {
        string[] arguments = ["null", "'foo'", "1", "@2020", "Now()", "{ 1 }", "Interval[@2020, @2021]"];
        var calls = new SystemLibrary()
            .OfType<IFunctionElement>()
            .SelectMany(function => Enumerable.Range(0, function.Overloads().Max(overload => overload.Operands.Count()) + 2)
                .SelectMany(count => arguments.SelectMany(argument =>
                {
                    string list(int length) => string.Join(", ", Enumerable.Repeat(argument, length));
                    var call = $"\"{function.Name}\"({list(count)})";
                    return count == 0 ? new[] { call } : [call, $"({argument}).\"{function.Name}\"({list(count - 1)})"];
                })))
            .Distinct()
            .ToArray();

        // Each call has a line of its own, by which its errors are found.
        var cql = string.Join('\n',
            [$"library Sweep version '1.0.0' {context}", .. calls.Select((call, index) => $"define D{index}: {call}")]);
        var library = new CqlToolkit(config: CqlToolkitConfig.Default)
            .MakeLibraries(cql)
            .Single();
        var errors = library
            .GetErrors()
            .Where(error => error.errorSeverity == ErrorSeverity.error)
            .ToLookup(error => error.startLine);

        errors.Should().NotBeEmpty();
        errors.Where(line => line.Count() > 1)
            .Select(line => $"{calls[line.Key - 2]}: {string.Join(" | ", line.Select(error => error.message))}")
            .Should().BeEmpty();

        var definitions = library.statements.ToDictionary(definition => definition.name, definition => definition.expression);
        // No system function translates to a FunctionRef, only descendants is called as a method, and only a null argument
        // gives a call that translates the type Any.
        calls.Where((call, index) => !errors.Contains(index + 2)
                && (definitions[$"D{index}"] is FunctionRef
                    || call.StartsWith('(') && definitions[$"D{index}"] is not Descendents
                    || definitions[$"D{index}"].resultTypeSpecifier == SystemTypes.AnyType && !call.Contains("null")))
            .Should().BeEmpty();
    }

    [DataTestMethod]
    [DataRow("Overlaps(Interval[1, 2], Interval[1, 2], 'day')", "Overlaps", "Interval<Integer>, Interval<Integer>, String")]
    [DataRow("Overlaps(Interval[1, 2], Interval[1, 2], 'foo')", "Overlaps", "Interval<Integer>, Interval<Integer>, String")]
    [DataRow("Overlaps(Interval[1, 2], Interval[1, 2], '3')", "Overlaps", "Interval<Integer>, Interval<Integer>, String")]
    [DataRow("SameAs(@2020, @2020, 'foo')", "SameAs", "Date, Date, String")]
    [DataRow("SameAs(@2020, @2020, 'Da' + 'y')", "SameAs", "Date, Date, String")]
    [DataRow("DateTimeComponentFrom(@2020, 'foo')", "DateTimeComponentFrom", "Date, String")]
    public void A_Precision_Argument_That_Names_No_Precision_Is_Reported(string call, string name, string signature)
    {
        var expression = Translate($"define ref: {call}", $"Could not resolve call to {name}({signature}).");

        ((IHasPrecision)expression).precisionSpecified.Should().BeFalse();
    }

    [TestMethod]
    public void A_Precision_Argument_That_Names_No_Precision_In_A_Call_That_Does_Not_Resolve_Is_Reported_Once()
    {
        Translate("define ref: Overlaps(Interval[1, 2], Interval[1, 2], 3)",
            "Could not resolve call to Overlaps(Interval<Integer>, Interval<Integer>, Integer).");
        Translate("define ref: Overlaps(null, Interval[1, 2], 3)",
            "Could not resolve call to Overlaps(*).");
    }

    [DataTestMethod]
    [DataRow("Length")]
    [DataRow("H")]
    public void A_Property_Of_This_Named_Like_A_Function_Resolves_To_The_Property(string name)
    {
        var expression = Translate($"define ref: ({{ Tuple {{ {name}: 2 }}, Tuple {{ {name}: 1 }} }}) X sort by {name}");

        expression.Should().BeOfType<Query>().Which.sort.by.Single()
            .Should().BeOfType<ByColumn>().Which.path.Should().Be(name);
    }

    [TestMethod]
    public void A_Function_Name_That_Is_No_Property_Of_This_Is_Not_Resolved()
    {
        Translate("define ref: ({ 1, 2 }) X sort by H", "Could not resolve identifier H in the current library.");
    }

    [TestMethod]
    public void A_Precision_Argument_That_Names_A_Precision_Is_Accepted()
    {
        var expression = Translate("define ref: SameAs(@2020, @2020, 'Day')");

        expression.Should().BeOfType<SameAs>().Which.precision.Should().Be(DateTimePrecision.Day);
    }

    /// <summary>
    /// Every function of the system library, called in function syntax with any number of arguments from none to one
    /// more than its longest signature takes, translates without an exception; a call that does not resolve has a
    /// located error. A precision-shaped last argument that names no precision is tried as well.
    /// </summary>
    [TestMethod]
    public void Every_System_Function_Translates_With_Any_Argument_Count()
    {
        var functions = new SystemLibrary()
            .OfType<IFunctionElement>()
            .Select(function => (function.Name, MaxArguments: function switch
            {
                OverloadedFunctionDef overloads => overloads.Functions.Max(f => f.Operands.Count()),
                IHasSignature signature => signature.Operands.Count(),
                _ => 0,
            }))
            .ToArray();
        functions.Should().NotBeEmpty();

        var calls = functions.SelectMany(function => Enumerable.Range(0, function.MaxArguments + 2).SelectMany(count =>
        {
            var nulls = Enumerable.Repeat("null", count).ToArray();
            string[][] argumentLists = count == 0 ? [nulls] : [nulls, [.. nulls[..^1], "'foo'"]];
            return argumentLists.Select(arguments => $"\"{function.Name}\"({string.Join(", ", arguments)})");
        }));

        var failures = new List<string>();
        foreach (var call in calls)
        {
            try
            {
                var cql = CqlLibraryString.Parse($"""
                    library Sweep version '1.0.0'

                    define ref: {call}
                    """);
                var library = new CqlToolkit(config: CqlToolkitConfig.Default)
                    .AddCqlLibraries([cql])
                    .TranslateToElm()
                    .ArtifactsById[cql]
                    .ResultElmLibrary!;
                var unlocated = library.GetErrors().Where(error => !error.startLineSpecified).ToArray();
                if (unlocated.Length > 0)
                    failures.Add($"{call}: error without a position: {unlocated[0].message}");
            }
            catch (Exception e)
            {
                failures.Add($"{call}: {e.GetType().Name}: {e.Message}");
            }
        }

        string.Join(Environment.NewLine, failures).Should().BeEmpty();
    }
}
