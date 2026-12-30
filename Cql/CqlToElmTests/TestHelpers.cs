/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using FluentAssertions.Primitives;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Test
{
    public static class TestHelpers
    {
        public static T ShouldDefine<T>(this Library l, string name) where T : IDefinitionElement
        {
            var f = l.statements.Should().Contain(s => s.name == name).Which.Should().BeOfType<T>().Subject;
            f.Name.Should().Be(name);

            return f;
        }


        public static T BeACorrectlyInitializedLibraryWithStatementOfType<T>(this ObjectAssertions l,
            bool requireLocalId = true)
        {

            var library = l.Subject switch
            {
                LibraryBuilder lb => lb.Build(),
                Library li => li,
                _ => null
            };
            library.Should().NotBeNull();
            library!.statements.Should().HaveCount(1);
            if (requireLocalId)
                library.statements[0].expression.localId.Should().NotBeNull();
            library.statements[0].expression.locator.Should().NotBeNull();

            return library.statements[0].expression.Should().BeOfType<T>().Subject;
        }

        public static void BeLiteralString(this ObjectAssertions l, string value)
        {
            var literal = l.Subject.Should().BeOfType<Literal>().Subject;
            literal.value.Should().Be(value);
            literal.resultTypeSpecifier.Should().Be(SystemTypes.StringType);
        }

        public static void BeLiteralBool(this ObjectAssertions l, bool b)
        {
            var literal = l.Subject.Should().BeOfType<Literal>().Subject;
            literal.value.Should().Be(b.ToString().ToLower(CultureInfo.InvariantCulture));
            literal.resultTypeSpecifier.Should().Be(SystemTypes.BooleanType);
        }

        public static void BeNullAs(this ObjectAssertions l, TypeSpecifier type)
        {
            var @as = l.Subject.Should().BeOfType<As>().Subject;
            @as.asTypeSpecifier.Should().Be(type);
            @as.resultTypeSpecifier.Should().Be(type);
            if (type is NamedTypeSpecifier nts)
            {
                @as.asType.Should().Be(nts.name);
                @as.resultTypeName.Should().Be(nts.name);
            }

        }

        public static void BeLiteralInteger(this ObjectAssertions l, int i)
        {
            var literal = l.Subject.Should().BeOfType<Literal>().Subject;
            literal.value.Should().Be(i.ToString(CultureInfo.InvariantCulture));
            literal.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType);
        }

        public static void BeLiteralDecimal(this ObjectAssertions l, decimal d)
        {
            var literal = l.Subject.Should().BeOfType<Literal>().Subject;
            literal.value.Should().Be(d.ToString(CultureInfo.InvariantCulture));
            literal.resultTypeSpecifier.Should().Be(SystemTypes.DecimalType);
        }

        public static void BeNullLiteral(this ObjectAssertions l)
        {
            var literal = l.Subject.Should().BeOfType<Null>().Subject;
            literal.resultTypeSpecifier.Should().Be(SystemTypes.AnyType);
        }

        public static void HaveType(this ObjectAssertions l, TypeSpecifier type)
        {
            if (l.Subject is Element subject)
            {
                subject.resultTypeSpecifier.Should().Be(type);
                if (type is NamedTypeSpecifier nts)
                {
                    subject.resultTypeName.Should().Be(nts.name);
                }
            }
            else Microsoft.VisualStudio.TestTools.UnitTesting.Assert.Fail("Subject is not an Expression");
        }

        /// <summary>
        /// The whole error of a call that is ambiguous, written as <c>Name(types)</c>, over the given overloads.
        /// </summary>
        public static string AmbiguousCall(string call, params string[] overloads) =>
            string.Concat(overloads.Select(overload => $"\t- {overload}").Prepend($"Call to {call} is ambiguous with:").Select(line => line + Environment.NewLine));

        public static T ShouldReportError<T>(this T e, params string[] errorTexts) where T : Element
        {
            var errors = e.GetErrors();

            errors.Should().NotBeEmpty();
            errors.Should().HaveCount(errorTexts.Length);

            for (var ix = 0; ix < errors.Length; ix++)
                errors[ix].message.Should().Match(errorTexts[ix]);

            return e;
        }

        /// <summary>
        /// Asserts that <paramref name="e"/> carries exactly one message, a semantic warning with the given text, and
        /// returns it.
        /// </summary>
        public static CqlToElmError ShouldHaveSingleWarning(this Element e, string message)
        {
            var warning = e.GetErrors().Should().ContainSingle().Subject;
            warning.errorSeverity.Should().Be(ErrorSeverity.warning);
            warning.errorType.Should().Be(ErrorType.semantic);
            warning.message.Should().Be(message);
            return warning;
        }

        /// <summary>
        /// The source span of a message, in the form of a locator: <c>startLine:startChar-endLine:endChar</c>.
        /// </summary>
        public static string Span(this CqlToElmError error) =>
            $"{error.startLine}:{error.startChar}-{error.endLine}:{error.endChar}";

        public static T ShouldSucceed<T>(this T e) where T : Element
        {
            var errors = e.GetErrors()
                              .Where(e => e.errorSeverity == ErrorSeverity.error)
                              .Select(e => e.message);
            errors.Should().BeEmpty();
            return e;
        }

        public static void BeNamedType(this ObjectAssertions l, string typeName)
        {
            l.Subject.Should().NotBeNull();
            l.Subject.Should().BeOfType<NamedTypeSpecifier>();
            var nts = (NamedTypeSpecifier)l.Subject;
            nts.name.Should().NotBeNull();
            nts.name.Should().Be(typeName);
        }
    }
}
