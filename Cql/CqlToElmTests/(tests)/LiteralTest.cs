/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Builtin;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Test
{
    using DateTime = Hl7.Cql.Elm.DateTime;

    [TestClass]

    public class LiteralTest : Base
    {
        private static InvocationBuilder InvocationBuilder => CreateCqlToolkit().GetInvocationBuilder();

        [TestMethod]
        public void String_Literal()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library DecimalTest version '1.0.0'

                define private String_Literal: 'test'
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Literal));
            {
                var literal = (Literal)library.statements[0].expression;
                Assert.IsNotNull(literal.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}String", literal.resultTypeName.Name);
                Assert.IsNotNull(literal.resultTypeSpecifier);
                Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}String", nts.name.Name);
                Assert.AreEqual("test", literal.value);
            }
        }

        #region Decimal

        [TestMethod]
        public void Decimal_Literal()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library DecimalTest version '1.0.0'

                define private Decimal_Literal: 1.0
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Literal));
            {
                var literal = (Literal)library.statements[0].expression;
                Assert.IsNotNull(literal.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}Decimal", literal.resultTypeName.Name);
                Assert.IsNotNull(literal.resultTypeSpecifier);
                Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}Decimal", nts.name.Name);
                Assert.AreEqual("1.0", literal.value);
            }
        }

        [TestMethod]
        public void Decimal_Negative_Literal()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library DecimalTest version '1.0.0'

                define private Decimal_Literal: -123.567
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Literal));
            {
                var literal = (Literal)library.statements[0].expression;
                Assert.IsNotNull(literal.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}Decimal", literal.resultTypeName.Name);
                Assert.IsNotNull(literal.resultTypeSpecifier);
                Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}Decimal", nts.name.Name);
                Assert.AreEqual("-123.567", literal.value);
            }
        }

        [DataTestMethod]
        [DataRow("0.123456789")]
        [DataRow("1.23456789012345678")]
        [DataRow("0.000000001")]
        public void Decimal_With_More_Than_8_Digits_After_The_Decimal_Point(string value)
        {
            // The reference translator accepts more than 8 digits after the decimal point; the specification is not
            // clear whether they are allowed, so the literal translates with a warning.
            var library = CreateCqlToolkit().MakeLibrary($"""
                library DecimalScale version '1.0.0'

                define private Decimal_Literal: {value}
                """);
            library.ShouldSucceed();
            library.GetErrors().Should().ContainSingle().Which.Should().Match<CqlToElmError>(e =>
                e.errorSeverity == ErrorSeverity.warning
                && e.message.StartsWith("Decimal literals with more than 8 digits after the decimal point"));

            var literal = library.statements.Single().expression.Should().BeOfType<Literal>().Subject;
            literal.valueType.Name.Should().Be($"{{{SystemUri}}}Decimal");
            literal.value.Should().Be(value);
            decimal.Parse(literal.value, System.Globalization.CultureInfo.InvariantCulture)
                   .ToString(System.Globalization.CultureInfo.InvariantCulture).Should().Be(value);
        }

        [DataTestMethod]
        [DataRow("1.0 included in Interval[0.000000001, 2.0]")]
        [DataRow("1.0 properly included in Interval[0.000000001, 2.0]")]
        public void A_Decimal_With_More_Than_8_Digits_After_The_Decimal_Point_In_A_Membership_Phrase(string expression)
        {
            var library = CreateCqlToolkit().MakeLibrary($"""
                library DecimalScaleIn version '1.0.0'

                define private Membership: {expression}
                """);
            library.ShouldSucceed();
            library.GetErrors().Should().ContainSingle().Which.errorSeverity.Should().Be(ErrorSeverity.warning);
        }

        [DataTestMethod]
        [DataRow("0.12345678")]
        [DataRow("1.000000000")] // trailing zeros do not change the value
        public void Decimal_With_At_Most_8_Significant_Digits_After_The_Decimal_Point_Has_No_Warning(string value)
        {
            CreateCqlToolkit().MakeLibrary($"""
                library DecimalScale8 version '1.0.0'

                define private Decimal_Literal: {value}
                """).GetErrors().Should().BeEmpty();
        }

        [DataTestMethod]
        [DataRow("79228162514264337593543950335.0")]         // decimal.MaxValue
        [DataRow("-123456789012345678901.12345678")]         // 29 significant digits
        [DataRow("0.0000000000000000000000000001")]          // 28 digits after the decimal point
        [DataRow("1.0000000000000000000000000000000")]       // trailing zeros do not count
        [DataRow("000000000012345678901234567890.12345678")] // leading zeros do not count
        public void Decimal_That_A_Net_Decimal_Holds_Exactly_Translates(string value)
        {
            var library = CreateCqlToolkit().MakeLibrary($"""
                library DecimalDigits version '1.0.0'

                define private Decimal_Literal: {value}
                """);
            library.ShouldSucceed();
            var literal = library.statements.Single().expression.Should().BeOfType<Literal>().Subject;
            decimal.TryParse(literal.value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var parsed)
                   .Should().BeTrue();
            // Leading zeros before and trailing zeros after the decimal point do not change the value, so they are
            // dropped from both sides; every other digit written must survive the parse.
            Canonical(parsed.ToString(System.Globalization.CultureInfo.InvariantCulture)).Should().Be(Canonical(value));

            static string Canonical(string text)
            {
                var sign = text.StartsWith('-') ? "-" : "";
                var parts = text.TrimStart('-').Split('.');
                var integerPart = parts[0].TrimStart('0');
                var fractionPart = parts.Length > 1 ? parts[1].TrimEnd('0') : "";
                return $"{sign}{(integerPart.Length == 0 ? "0" : integerPart)}.{fractionPart}";
            }
        }

        [DataTestMethod]
        [DataRow("100000000000000000000.0")]                // 10^20, the first whole number above the maximum
        [DataRow("-123456789012345678901.12345678")]        // 21 digits before the decimal point
        [DataRow("10000000000000000000000000000.00000000")] // 10^28, the upstream Decimal10Pow28 case
        [DataRow("-10000000000000000000000000000.00000000")] // the upstream DecimalNeg10Pow28 case
        public void Decimal_Above_The_Specification_Maximum_Translates_With_A_Warning(string value)
        {
            // The reference translator accepts a Decimal literal above the specification's maximum
            // 99999999999999999999.99999999, so it translates with a warning as long as a .NET decimal holds it.
            var library = CreateCqlToolkit().MakeLibrary($"""
                library DecimalRange version '1.0.0'

                define private Decimal_Literal: {value}
                """);
            library.ShouldSucceed();
            library.GetErrors().Should().ContainSingle(e =>
                e.errorSeverity == ErrorSeverity.warning
                && e.message.StartsWith("Decimal literals greater than 99999999999999999999.99999999 in magnitude"));
        }

        [DataTestMethod]
        [DataRow("99999999999999999999.99999999")]  // the specification maximum
        [DataRow("-99999999999999999999.99999999")] // the specification minimum
        [DataRow("0099999999999999999999.999999990")] // leading and trailing zeros do not count
        public void Decimal_At_The_Specification_Maximum_Has_No_Warning(string value)
        {
            CreateCqlToolkit().MakeLibrary($"""
                library DecimalRange version '1.0.0'

                define private Decimal_Literal: {value}
                """).GetErrors().Should().BeEmpty();
        }

        [DataTestMethod]
        [DataRow("79228162514264337593543950336.0")]  // decimal.MaxValue + 1
        [DataRow("0.00000000000000000000000000001")]  // 29 digits after the decimal point
        [DataRow("0.12345678901234567890123456789")]  // 29 digits after the decimal point
        [DataRow("123456789012345678901234567890.0")] // above decimal.MaxValue
        public void Decimal_Or_Quantity_That_A_Net_Decimal_Cannot_Hold_Exactly_Is_An_Error(string value)
        {
            // decimal.Parse would round or overflow on these; the reference translator accepts them.
            var parses = decimal.TryParse(value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var parsed);
            (parses && parsed.ToString(System.Globalization.CultureInfo.InvariantCulture).TrimEnd('0') == value.TrimEnd('0')).Should().BeFalse();

            CreateCqlToolkit().MakeLibrary($"""
                library DecimalDigits version '1.0.0'

                define private Decimal_Literal: {value}
                """, "Decimal literals must be representable exactly: *");

            // The value of a quantity has the same limit.
            CreateCqlToolkit().MakeLibrary($"""
                library QuantityDigits version '1.0.0'

                define private Quantity_Literal: {value} 'mg'
                """, "Quantity values must be representable exactly: *");
        }

        [DataTestMethod]
        [DataRow("123456789012345678901234567890.0", 33, 64)]  // above decimal.MaxValue
        [DataRow("-123456789012345678901234567890.0", 33, 65)] // below decimal.MinValue, located with its sign
        [DataRow("0.12345678901234567890123456789", 33, 63)]   // 29 digits after the decimal point
        public void Without_ValidateLiterals_A_Decimal_That_A_Net_Decimal_Cannot_Hold_Is_Still_A_Located_Error(string value, int startChar, int endChar)
        {
            var library = CreateCqlToolkit(ValidateLiterals: false).MakeLibrary($"""
                library DecimalUncheckedError version '1.0.0'

                define private Decimal_Literal: {value}
                define private Other: 1.5
                """, "Decimal literals must be representable exactly: *");

            var error = library.GetErrors().Should().ContainSingle().Subject;
            (error.startLine, error.startChar, error.endLine, error.endChar).Should().Be((3, startChar, 3, endChar));
            library.ShouldDefine<ExpressionDef>("Other").expression.Should().BeOfType<Literal>()
                   .Which.Should().HaveType(SystemTypes.DecimalType);
        }

        [TestMethod]
        public void Without_ValidateLiterals_A_Decimal_Gets_No_Warning()
        {
            CreateCqlToolkit(ValidateLiterals: false).MakeLibrary("""
                library DecimalUnchecked version '1.0.0'

                define private Scale: 0.123456789
                define private Range: 100000000000000000000.0
                """).GetErrors().Should().BeEmpty();
        }

        #endregion

        #region Integer


        [TestMethod]
        public void Integer_Literal()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library IntegerTest version '1.0.0'

                define private Integer_Literal: 1
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Literal));
            {
                var literal = (Literal)library.statements[0].expression;
                Assert.IsNotNull(literal.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                Assert.IsNotNull(literal.resultTypeSpecifier);
                Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}Integer", nts.name.Name);
                Assert.AreEqual("1", literal.value);
            }
        }

        [TestMethod]
        public void Integer_Negative()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library IntegerTest version '1.0.0'

                define private Integer_Literal: -123456789
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Literal));
            {
                var literal = (Literal)library.statements[0].expression;
                Assert.IsNotNull(literal.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                Assert.IsNotNull(literal.resultTypeSpecifier);
                Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}Integer", nts.name.Name);
                Assert.AreEqual("-123456789", literal.value);
            }
        }

        [TestMethod]
        public void IntegerOverflows()
        {
            // minimum long is -9,223,372,036,854,775,808
            CreateCqlToolkit().MakeLibrary("""
                library IntegerOverflows version '1.0.0'

                define private Overflow_Literal: -9223372036854775809
                """, "Unparseable numeric literal*.");

            CreateCqlToolkit().MakeLibrary("""
                library IntegerOverflows version '1.0.0'

                define private Overflow_Literal: 9223372036854775808
                """, "Unparseable numeric literal*.");
        }

        [DataTestMethod]
        [DataRow("9223372036854775808", 32, 50)]    // above long.MaxValue
        [DataRow("3000000000", 32, 41)]             // above int.MaxValue, and Longs require the L suffix
        [DataRow("2147483648", 32, 41)]             // int.MaxValue + 1
        [DataRow("99999999999999999999L", 32, 52)]  // above long.MaxValue
        [DataRow("9223372036854775808L", 32, 51)]   // long.MaxValue + 1
        public void Without_ValidateLiterals_An_Integer_Or_Long_That_Does_Not_Fit_Its_Type_Is_Still_A_Located_Error(string value, int startChar, int endChar) =>
            ShouldReportOneLocatedRangeError(value, startChar, endChar);

        [DataTestMethod]
        [DataRow("-9223372036854775809", 32, 51)]   // below long.MinValue
        [DataRow("-2147483649", 32, 42)]            // int.MinValue - 1, and Longs require the L suffix
        [DataRow("-99999999999999999999L", 32, 53)] // below long.MinValue
        [DataRow("-9223372036854775809L", 32, 52)]  // long.MinValue - 1
        [DataRow("-9223372036854775808", 32, 51)]   // long.MinValue, but Longs require the L suffix
        [DataRow("-09223372036854775808", 32, 52)]  // the same with a leading zero
        public void Without_ValidateLiterals_A_Negative_Integer_Or_Long_That_Does_Not_Fit_Its_Type_Is_Still_A_Located_Error(string value, int startChar, int endChar) =>
            ShouldReportOneLocatedRangeError(value, startChar, endChar);

        /// <summary>
        /// Translates <paramref name="value"/> with <see cref="CqlToolkitConfig.ValidateLiterals"/> off, and checks that
        /// it gets exactly one semantic error, on the number with its sign. A Long literal keeps its type; an unsuffixed
        /// number is left without one.
        /// </summary>
        private static void ShouldReportOneLocatedRangeError(string value, int startChar, int endChar)
        {
            var isLong = value.EndsWith('L');
            var unsigned = value.TrimStart('-').TrimEnd('L');
            var library = CreateCqlToolkit(ValidateLiterals: false).MakeLibrary($"""
                library NumberUncheckedError version '1.0.0'

                define private Number_Literal: {value}
                define private Other: 1
                """, isLong ? $"Unparseable long literal '{unsigned}'." : $"Unparseable numeric literal '{unsigned}'.");

            var error = library.GetErrors().Should().ContainSingle().Subject;
            (error.startLine, error.startChar, error.endLine, error.endChar).Should().Be((3, startChar, 3, endChar));
            // The conformance suite classes a number out of range as a semantic error, not a syntax error.
            error.errorType.Should().Be(ErrorType.semantic);
            var literal = library.ShouldDefine<ExpressionDef>("Number_Literal").expression.Should().BeOfType<Literal>().Subject;
            if (isLong)
            {
                literal.Should().HaveType(SystemTypes.LongType);
                literal.valueType.Should().Be(SystemTypes.LongType.name);
            }
            else
            {
                literal.resultTypeSpecifier.Should().BeNull();
                literal.resultTypeName.Should().BeNull();
                literal.valueType.Should().BeNull();
            }
            literal.value.Should().Be(value.TrimEnd('L'));
            library.ShouldDefine<ExpressionDef>("Other").expression.Should().BeOfType<Literal>()
                   .Which.Should().HaveType(SystemTypes.IntegerType);
        }

        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void Without_LongsRequireSuffix_An_Unsuffixed_Number_Is_A_Long_Up_To_The_Range_Of_A_Long(bool validateLiterals)
        {
            var library = CreateCqlToolkit(ValidateLiterals: validateLiterals, LongsRequireSuffix: false).MakeLibrary("""
                library NumberWithoutSuffix version '1.0.0'

                define private Long_Literal: 3000000000
                define private Long_Maximum: 9223372036854775807
                define private Long_Minimum: -9223372036854775808
                define private Above_Long: 9223372036854775808
                define private Below_Long: -9223372036854775809
                """, "Unparseable numeric literal '9223372036854775808'.", "Unparseable numeric literal '9223372036854775809'.");

            foreach (var name in new[] { "Long_Literal", "Long_Maximum", "Long_Minimum" })
                library.ShouldDefine<ExpressionDef>(name).expression.Should().BeOfType<Literal>()
                       .Which.Should().HaveType(SystemTypes.LongType);
            library.ShouldDefine<ExpressionDef>("Long_Minimum").expression.Should().BeOfType<Literal>()
                   .Which.value.Should().Be("-9223372036854775808");
        }

        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void An_Integer_That_Does_Not_Fit_Its_Type_Gets_Its_Located_Error_In_An_Expression_Whatever_ValidateLiterals_Says(bool validateLiterals)
        {
            var cql = CqlLibraryString.Parse("""
                library NumberInExpression version '1.0.0'

                define private Sum: 3000000000 + 1
                """);
            var library = CreateCqlToolkit(ValidateLiterals: validateLiterals).AddCqlLibraries([cql])
                                                                            .TranslateToElm()
                                                                            .ArtifactsById[cql].ResultElmLibrary!;

            var error = library.GetErrors().Should().ContainSingle(e => e.message == "Unparseable numeric literal '3000000000'.").Subject;
            (error.startLine, error.startChar, error.endLine, error.endChar).Should().Be((3, 21, 3, 30));
        }

        [DataTestMethod]
        [DataRow("- -2147483648", false, true)]
        [DataRow("-(-2147483648)", false, true)]
        [DataRow("- -9223372036854775808L", true, true)]
        [DataRow("- -9223372036854775808", true, false)]
        public void Negating_The_Minimum_Integer_Or_Long_Is_A_Negate_Not_A_Literal_Out_Of_Range(string expression, bool isLong, bool longsRequireSuffix)
        {
            var type = isLong ? SystemTypes.LongType : SystemTypes.IntegerType;
            var library = CreateCqlToolkit(LongsRequireSuffix: longsRequireSuffix).MakeLibrary($"""
                library NegatedMinimum version '1.0.0'

                define private Negated_Minimum: {expression}
                """);

            var negate = library.ShouldDefine<ExpressionDef>("Negated_Minimum").expression.Should().BeOfType<Negate>().Subject;
            negate.Should().HaveType(type);
            var operand = negate.operand.Should().BeOfType<Literal>().Subject;
            operand.Should().HaveType(type);
            operand.value.Should().Be(isLong ? "-9223372036854775808" : "-2147483648");
        }

        [TestMethod]
        public void Without_ValidateLiterals_The_Minimum_Integer_And_Long_Translate_Without_Errors()
        {
            var library = CreateCqlToolkit(ValidateLiterals: false).MakeLibrary("""
                library NumberMinimum version '1.0.0'

                define private Integer_Minimum: -2147483648
                define private Long_Minimum: -9223372036854775808L
                """);

            library.ShouldDefine<ExpressionDef>("Integer_Minimum").expression.Should().BeOfType<Literal>()
                   .Which.Should().HaveType(SystemTypes.IntegerType);
            library.ShouldDefine<ExpressionDef>("Long_Minimum").expression.Should().BeOfType<Literal>()
                   .Which.Should().HaveType(SystemTypes.LongType);
        }

        [DataTestMethod]
        [DataRow("-02147483648", false, true)]
        [DataRow("-(2147483648)", false, true)]
        [DataRow("- ( 02147483648 )", false, true)]
        [DataRow("-(2147483648)", false, false)]   // the minimum Integer, although 2147483648 alone is a Long here
        [DataRow("-02147483648", false, false)]
        [DataRow("-09223372036854775808L", true, true)]
        [DataRow("-(9223372036854775808L)", true, true)]
        [DataRow("-09223372036854775808", true, false)]
        [DataRow("-(9223372036854775808)", true, false)]
        public void The_Minimum_Integer_Or_Long_Is_A_Literal_However_It_Is_Written(string expression, bool isLong, bool longsRequireSuffix)
        {
            var library = CreateCqlToolkit(LongsRequireSuffix: longsRequireSuffix).MakeLibrary($"""
                library NumberMinimumSpelling version '1.0.0'

                define private Minimum: {expression}
                """);

            var literal = library.ShouldDefine<ExpressionDef>("Minimum").expression.Should().BeOfType<Literal>().Subject;
            literal.Should().HaveType(isLong ? SystemTypes.LongType : SystemTypes.IntegerType);
            literal.value.Should().Be(isLong ? "-9223372036854775808" : "-2147483648");
            Run(literal, library).Should().Be(isLong ? (object)long.MinValue : int.MinValue);
        }

        [TestMethod]
        public void Integer_And_Long_Literals_Are_Parsed_Independently_Of_The_Current_Culture()
        {
            // Only digits reach these parses, and no real culture changes how digits parse, so the culture here is
            // nl-NL with its positive sign set to "1": a culture-dependent parse reads "1" as a sign without digits,
            // and "12" as +2.
            var culture = CultureInfo.CurrentCulture;
            try
            {
                var digitSign = (CultureInfo)CultureInfo.GetCultureInfo("nl-NL").Clone();
                digitSign.NumberFormat.PositiveSign = "1";
                CultureInfo.CurrentCulture = digitSign;

                var library = CreateCqlToolkit().MakeLibrary("""
                    library NumberCulture version '1.0.0'

                    define private Integer_Literal: 1
                    define private Long_Literal: 12L
                    """);
                library.GetErrors().Should().BeEmpty();
                var integer = library.ShouldDefine<ExpressionDef>("Integer_Literal").expression.Should().BeOfType<Literal>().Subject;
                integer.Should().HaveType(SystemTypes.IntegerType);
                integer.value.Should().Be("1");
                var @long = library.ShouldDefine<ExpressionDef>("Long_Literal").expression.Should().BeOfType<Literal>().Subject;
                @long.Should().HaveType(SystemTypes.LongType);
                @long.value.Should().Be("12");
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        }

        #endregion

        #region Long

        [TestMethod]
        public void Long_Literal()
        {
            // max value of an int is 2,147,483,647
            // this will be parsed as a long
            var library = CreateCqlToolkit().MakeLibrary("""
                library LongTest version '1.0.0'

                define private Long_Literal: 2147483648L
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Literal));
            {
                var literal = (Literal)library.statements[0].expression;
                Assert.IsNotNull(literal.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}Long", literal.resultTypeName.Name);
                Assert.IsNotNull(literal.resultTypeSpecifier);
                Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}Long", nts.name.Name);
                Assert.AreEqual("2147483648", literal.value);
            }
        }
        [TestMethod]
        public void Long_Negative()
        {
            // max value of an int is 2,147,483,647
            // this will be parsed as a long
            var library = CreateCqlToolkit().MakeLibrary("""
                library LongTest version '1.0.0'

                define private Long_Literal:  -2147483649L
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Literal));
            {
                var literal = (Literal)library.statements[0].expression;
                Assert.IsNotNull(literal.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}Long", literal.resultTypeName.Name);
                Assert.IsNotNull(literal.resultTypeSpecifier);
                Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}Long", nts.name.Name);
                Assert.AreEqual("-2147483649", literal.value);
            }
        }

        [TestMethod]

        public void Long_MinValue()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("-9223372036854775808L");
            var literal = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Literal>(false);
            literal.Should().HaveType(SystemTypes.LongType);
        }

        #endregion



        [TestMethod]
        public void Boolean_Literal()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library TrueTest version '1.0.0'

                define private True_Literal: true
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Literal));
            {
                var literal = (Literal)library.statements[0].expression;
                Assert.IsNotNull(literal.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}Boolean", literal.resultTypeName.Name);
                Assert.IsNotNull(literal.resultTypeSpecifier);
                Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}Boolean", nts.name.Name);
                Assert.AreEqual("true", literal.value);
            }

            library = CreateCqlToolkit().MakeLibrary("""
                library FalseTest version '1.0.0'

                define private False_Literal: false
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Literal));
            {
                var literal = (Literal)library.statements[0].expression;
                Assert.IsNotNull(literal.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}Boolean", literal.resultTypeName.Name);
                Assert.IsNotNull(literal.resultTypeSpecifier);
                Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}Boolean", nts.name.Name);
                Assert.AreEqual("false", literal.value);
            }

        }

        [TestMethod]
        public void Null_Literal()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library NullTest version '1.0.0'

                define private Null_Test: null
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Null));
            {
                var @null = (Null)library.statements[0].expression;
                Assert.IsNotNull(@null.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}Any", @null.resultTypeName.Name);
                Assert.IsNotNull(@null.resultTypeSpecifier);
                Assert.IsInstanceOfType(@null.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)@null.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}Any", nts.name.Name);
            }
        }

        #region Date

        [TestMethod]
        public void Date_Literal_Day_Precision()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library DateTest version '1.0.0'

                define private Date_Literal: @2023-01-02
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Date));
            {
                var date = (Date)library.statements[0].expression;
                Assert.IsNotNull(date.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}Date", date.resultTypeName.Name);
                Assert.IsNotNull(date.resultTypeSpecifier);
                Assert.IsInstanceOfType(date.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)date.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}Date", nts.name.Name);
                Assert.IsNotNull(date.year);
                Assert.IsInstanceOfType(date.year, typeof(Literal));
                {
                    var literal = (Literal)date.year;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("2023", literal.value);
                }
                Assert.IsNotNull(date.month);
                Assert.IsInstanceOfType(date.month, typeof(Literal));
                {
                    var literal = (Literal)date.month;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("1", literal.value);
                }
                Assert.IsNotNull(date.day);
                Assert.IsInstanceOfType(date.day, typeof(Literal));
                {
                    var literal = (Literal)date.day;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("2", literal.value);
                }
            }
        }

        [TestMethod]
        public void Date_Literal_Month_Precision()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library DateTest version '1.0.0'

                define private Date_Literal: @2023-01
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Date));
            {
                var date = (Date)library.statements[0].expression;
                Assert.IsNotNull(date.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}Date", date.resultTypeName.Name);
                Assert.IsNotNull(date.resultTypeSpecifier);
                Assert.IsInstanceOfType(date.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)date.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}Date", nts.name.Name);
                Assert.IsNotNull(date.year);
                Assert.IsInstanceOfType(date.year, typeof(Literal));
                {
                    var literal = (Literal)date.year;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("2023", literal.value);
                }
                Assert.IsNotNull(date.month);
                Assert.IsInstanceOfType(date.month, typeof(Literal));
                {
                    var literal = (Literal)date.month;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("1", literal.value);
                }
                Assert.IsNull(date.day);
            }
        }

        [TestMethod]
        public void Date_Literal_Year_Precision()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library DateTest version '1.0.0'

                define private Date_Literal: @2023
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Date));
            {
                var date = (Date)library.statements[0].expression;
                Assert.IsNotNull(date.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}Date", date.resultTypeName.Name);
                Assert.IsNotNull(date.resultTypeSpecifier);
                Assert.IsInstanceOfType(date.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)date.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}Date", nts.name.Name);
                Assert.IsNotNull(date.year);
                Assert.IsInstanceOfType(date.year, typeof(Literal));
                {
                    var literal = (Literal)date.year;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("2023", literal.value);
                }
                Assert.IsNull(date.month);
                Assert.IsNull(date.day);

            }
        }

        #endregion

        #region DateTime

        [TestMethod]
        public void DateTime_Literal_Millisecond_Precision()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library DateTest version '1.0.0'

                define private Date_Literal: @2023-01-02T01:23:45.678+01:30
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(DateTime));
            {
                var dateTime = (DateTime)library.statements[0].expression;
                Assert.IsNotNull(dateTime.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}DateTime", dateTime.resultTypeName.Name);
                Assert.IsNotNull(dateTime.resultTypeSpecifier);
                Assert.IsInstanceOfType(dateTime.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)dateTime.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}DateTime", nts.name.Name);
                Assert.IsNotNull(dateTime.year);
                Assert.IsInstanceOfType(dateTime.year, typeof(Literal));
                {
                    var literal = (Literal)dateTime.year;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("2023", literal.value);
                }
                Assert.IsNotNull(dateTime.month);
                Assert.IsInstanceOfType(dateTime.month, typeof(Literal));
                {
                    var literal = (Literal)dateTime.month;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("1", literal.value);
                }
                Assert.IsNotNull(dateTime.day);
                Assert.IsInstanceOfType(dateTime.day, typeof(Literal));
                {
                    var literal = (Literal)dateTime.day;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("2", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.hour, typeof(Literal));
                {
                    var literal = (Literal)dateTime.hour;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("1", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.minute, typeof(Literal));
                {
                    var literal = (Literal)dateTime.minute;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("23", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.second, typeof(Literal));
                {
                    var literal = (Literal)dateTime.second;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("45", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.millisecond, typeof(Literal));
                {
                    var literal = (Literal)dateTime.millisecond;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("678", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.timezoneOffset, typeof(Literal));
                {
                    var literal = (Literal)dateTime.timezoneOffset;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Decimal", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Decimal", ints.name.Name);
                    Assert.AreEqual("1.5", literal.value);
                }
            }
        }

        [TestMethod]
        public void DateTime_Literal_Second_Precision()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library DateTest version '1.0.0'

                define private Date_Literal: @2023-01-02T01:23:45+01:30
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(DateTime));
            {
                var dateTime = (DateTime)library.statements[0].expression;
                Assert.IsNotNull(dateTime.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}DateTime", dateTime.resultTypeName.Name);
                Assert.IsNotNull(dateTime.resultTypeSpecifier);
                Assert.IsInstanceOfType(dateTime.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)dateTime.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}DateTime", nts.name.Name);
                Assert.IsNotNull(dateTime.year);
                Assert.IsInstanceOfType(dateTime.year, typeof(Literal));
                {
                    var literal = (Literal)dateTime.year;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("2023", literal.value);
                }
                Assert.IsNotNull(dateTime.month);
                Assert.IsInstanceOfType(dateTime.month, typeof(Literal));
                {
                    var literal = (Literal)dateTime.month;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("1", literal.value);
                }
                Assert.IsNotNull(dateTime.day);
                Assert.IsInstanceOfType(dateTime.day, typeof(Literal));
                {
                    var literal = (Literal)dateTime.day;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("2", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.hour, typeof(Literal));
                {
                    var literal = (Literal)dateTime.hour;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("1", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.minute, typeof(Literal));
                {
                    var literal = (Literal)dateTime.minute;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("23", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.second, typeof(Literal));
                {
                    var literal = (Literal)dateTime.second;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("45", literal.value);
                }
                Assert.IsNull(dateTime.millisecond);
                Assert.IsInstanceOfType(dateTime.timezoneOffset, typeof(Literal));
                {
                    var literal = (Literal)dateTime.timezoneOffset;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Decimal", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Decimal", ints.name.Name);
                    Assert.AreEqual("1.5", literal.value);
                }
            }
        }

        [TestMethod]
        public void DateTime_Literal_Minute_Precision()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library DateTest version '1.0.0'

                define private Date_Literal: @2023-01-02T01:23+01:30
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(DateTime));
            {
                var dateTime = (DateTime)library.statements[0].expression;
                Assert.IsNotNull(dateTime.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}DateTime", dateTime.resultTypeName.Name);
                Assert.IsNotNull(dateTime.resultTypeSpecifier);
                Assert.IsInstanceOfType(dateTime.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)dateTime.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}DateTime", nts.name.Name);
                Assert.IsNotNull(dateTime.year);
                Assert.IsInstanceOfType(dateTime.year, typeof(Literal));
                {
                    var literal = (Literal)dateTime.year;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("2023", literal.value);
                }
                Assert.IsNotNull(dateTime.month);
                Assert.IsInstanceOfType(dateTime.month, typeof(Literal));
                {
                    var literal = (Literal)dateTime.month;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("1", literal.value);
                }
                Assert.IsNotNull(dateTime.day);
                Assert.IsInstanceOfType(dateTime.day, typeof(Literal));
                {
                    var literal = (Literal)dateTime.day;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("2", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.hour, typeof(Literal));
                {
                    var literal = (Literal)dateTime.hour;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("1", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.minute, typeof(Literal));
                {
                    var literal = (Literal)dateTime.minute;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("23", literal.value);
                }
                Assert.IsNull(dateTime.second);
                Assert.IsNull(dateTime.millisecond);
                Assert.IsInstanceOfType(dateTime.timezoneOffset, typeof(Literal));
                {
                    var literal = (Literal)dateTime.timezoneOffset;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Decimal", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Decimal", ints.name.Name);
                    Assert.AreEqual("1.5", literal.value);
                }
            }
        }

        [TestMethod]
        public void DateTime_Literal_Hour_Precision()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library DateTest version '1.0.0'

                define private Date_Literal: @2023-01-02T01+01:30
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(DateTime));
            {
                var dateTime = (DateTime)library.statements[0].expression;
                Assert.IsNotNull(dateTime.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}DateTime", dateTime.resultTypeName.Name);
                Assert.IsNotNull(dateTime.resultTypeSpecifier);
                Assert.IsInstanceOfType(dateTime.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)dateTime.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}DateTime", nts.name.Name);
                Assert.IsNotNull(dateTime.year);
                Assert.IsInstanceOfType(dateTime.year, typeof(Literal));
                {
                    var literal = (Literal)dateTime.year;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("2023", literal.value);
                }
                Assert.IsNotNull(dateTime.month);
                Assert.IsInstanceOfType(dateTime.month, typeof(Literal));
                {
                    var literal = (Literal)dateTime.month;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("1", literal.value);
                }
                Assert.IsNotNull(dateTime.day);
                Assert.IsInstanceOfType(dateTime.day, typeof(Literal));
                {
                    var literal = (Literal)dateTime.day;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("2", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.hour, typeof(Literal));
                {
                    var literal = (Literal)dateTime.hour;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("1", literal.value);
                }
                Assert.IsNull(dateTime.minute);
                Assert.IsNull(dateTime.second);
                Assert.IsNull(dateTime.millisecond);
                Assert.IsInstanceOfType(dateTime.timezoneOffset, typeof(Literal));
                {
                    var literal = (Literal)dateTime.timezoneOffset;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Decimal", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Decimal", ints.name.Name);
                    Assert.AreEqual("1.5", literal.value);
                }
            }
        }

        [TestMethod]
        public void DateTime_Literal_Hour_Precision_NoOffset()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library DateTest version '1.0.0'

                define private Date_Literal: @2023-01-02T01
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(DateTime));
            {
                var dateTime = (DateTime)library.statements[0].expression;
                Assert.IsNotNull(dateTime.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}DateTime", dateTime.resultTypeName.Name);
                Assert.IsNotNull(dateTime.resultTypeSpecifier);
                Assert.IsInstanceOfType(dateTime.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)dateTime.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}DateTime", nts.name.Name);
                Assert.IsNotNull(dateTime.year);
                Assert.IsInstanceOfType(dateTime.year, typeof(Literal));
                {
                    var literal = (Literal)dateTime.year;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("2023", literal.value);
                }
                Assert.IsNotNull(dateTime.month);
                Assert.IsInstanceOfType(dateTime.month, typeof(Literal));
                {
                    var literal = (Literal)dateTime.month;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("1", literal.value);
                }
                Assert.IsNotNull(dateTime.day);
                Assert.IsInstanceOfType(dateTime.day, typeof(Literal));
                {
                    var literal = (Literal)dateTime.day;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("2", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.hour, typeof(Literal));
                {
                    var literal = (Literal)dateTime.hour;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("1", literal.value);
                }
                Assert.IsNull(dateTime.minute);
                Assert.IsNull(dateTime.second);
                Assert.IsNull(dateTime.millisecond);
                Assert.IsNull(dateTime.timezoneOffset);
            }
        }

        [TestMethod]
        public void DateTime_Literal_T()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("@2016T");
            var dt = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<DateTime>();
            var yearLiteral = dt.year.Should().BeOfType<Literal>().Subject;
            yearLiteral.value.Should().Be("2016");
            dt.month.Should().BeNull();
        }

        [TestMethod]
        public void Time_Literal_Millisecond_Precision()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library TimeTest version '1.0.0'

                define private Time_Literal: @T01:23:45.678
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Time));
            {
                var dateTime = (Time)library.statements[0].expression;
                Assert.IsNotNull(dateTime.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}Time", dateTime.resultTypeName.Name);
                Assert.IsNotNull(dateTime.resultTypeSpecifier);
                Assert.IsInstanceOfType(dateTime.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)dateTime.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}Time", nts.name.Name);
                Assert.IsInstanceOfType(dateTime.hour, typeof(Literal));
                {
                    var literal = (Literal)dateTime.hour;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("1", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.minute, typeof(Literal));
                {
                    var literal = (Literal)dateTime.minute;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("23", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.second, typeof(Literal));
                {
                    var literal = (Literal)dateTime.second;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("45", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.millisecond, typeof(Literal));
                {
                    var literal = (Literal)dateTime.millisecond;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("678", literal.value);
                }
            }
        }

        #endregion

        #region Time

        [TestMethod]
        public void Time_Literal_Second_Precision()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library TimeTest version '1.0.0'

                define private Time_Literal: @T01:23:45
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Time));
            {
                var dateTime = (Time)library.statements[0].expression;
                Assert.IsNotNull(dateTime.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}Time", dateTime.resultTypeName.Name);
                Assert.IsNotNull(dateTime.resultTypeSpecifier);
                Assert.IsInstanceOfType(dateTime.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)dateTime.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}Time", nts.name.Name);
                Assert.IsInstanceOfType(dateTime.hour, typeof(Literal));
                {
                    var literal = (Literal)dateTime.hour;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("1", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.minute, typeof(Literal));
                {
                    var literal = (Literal)dateTime.minute;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("23", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.second, typeof(Literal));
                {
                    var literal = (Literal)dateTime.second;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("45", literal.value);
                }
                Assert.IsNull(dateTime.millisecond);
            }
        }

        [TestMethod]
        public void Time_Literal_Minute_Precision()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library TimeTest version '1.0.0'

                define private Time_Literal: @T01:23
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Time));
            {
                var dateTime = (Time)library.statements[0].expression;
                Assert.IsNotNull(dateTime.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}Time", dateTime.resultTypeName.Name);
                Assert.IsNotNull(dateTime.resultTypeSpecifier);
                Assert.IsInstanceOfType(dateTime.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)dateTime.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}Time", nts.name.Name);
                Assert.IsInstanceOfType(dateTime.hour, typeof(Literal));
                {
                    var literal = (Literal)dateTime.hour;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("1", literal.value);
                }
                Assert.IsInstanceOfType(dateTime.minute, typeof(Literal));
                {
                    var literal = (Literal)dateTime.minute;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("23", literal.value);
                }
                Assert.IsNull(dateTime.second);
                Assert.IsNull(dateTime.millisecond);
            }
        }

        [TestMethod]
        public void Time_Literal_Hour_Precision()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library TimeTest version '1.0.0'

                define private Time_Literal: @T01
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Time));
            {
                var dateTime = (Time)library.statements[0].expression;
                Assert.IsNotNull(dateTime.resultTypeName);
                Assert.AreEqual($"{{{SystemUri}}}Time", dateTime.resultTypeName.Name);
                Assert.IsNotNull(dateTime.resultTypeSpecifier);
                Assert.IsInstanceOfType(dateTime.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                var nts = (NamedTypeSpecifier)dateTime.resultTypeSpecifier;
                Assert.IsNotNull(nts.name);
                Assert.IsNotNull(nts.name.Name);
                Assert.AreEqual($"{{{SystemUri}}}Time", nts.name.Name);
                Assert.IsInstanceOfType(dateTime.hour, typeof(Literal));
                {
                    var literal = (Literal)dateTime.hour;
                    Assert.IsNotNull(literal.resultTypeName);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", literal.resultTypeName.Name);
                    Assert.IsNotNull(literal.resultTypeSpecifier);
                    Assert.IsInstanceOfType(literal.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                    var ints = (NamedTypeSpecifier)literal.resultTypeSpecifier;
                    Assert.IsNotNull(ints.name);
                    Assert.IsNotNull(ints.name.Name);
                    Assert.AreEqual($"{{{SystemUri}}}Integer", ints.name.Name);
                    Assert.AreEqual("1", literal.value);
                }
                Assert.IsNull(dateTime.minute);
                Assert.IsNull(dateTime.second);
                Assert.IsNull(dateTime.millisecond);
            }
        }

        #endregion

        #region Quantity

        [TestMethod]
        public void Quantity_Literal()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library QuantityTest version '1.0.0'

                define private Quantity_Literal: 6.2 'gm/cm3'
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Quantity));
            {
                var quantity = (Quantity)library.statements[0].expression;
                Assert.IsNotNull(quantity.localId);
                Assert.IsNotNull(quantity.locator);
                Assert.AreEqual(6.2m, quantity.value);
                Assert.AreEqual("gm/cm3", quantity.unit);
            }
        }

        [TestMethod]
        public void Quantity_Year()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library QuantityTest version '1.0.0'

                define private Quantity_Literal: 6 year
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Quantity));
            {
                var quantity = (Quantity)library.statements[0].expression;
                Assert.IsNotNull(quantity.localId);
                Assert.IsNotNull(quantity.locator);
                Assert.AreEqual(6m, quantity.value);
                Assert.AreEqual("year", quantity.unit);
            }
        }

        [TestMethod]
        public void Quantity_Years()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library QuantityTest version '1.0.0'

                define private Quantity_Literal: 6 years
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Quantity));
            {
                var quantity = (Quantity)library.statements[0].expression;
                Assert.IsNotNull(quantity.localId);
                Assert.IsNotNull(quantity.locator);
                Assert.AreEqual(6m, quantity.value);
                Assert.AreEqual("years", quantity.unit);
            }
        }

        [TestMethod]
        public void Quantity_Month()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library QuantityTest version '1.0.0'

                define private Quantity_Literal: 1.245671213 month
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Quantity));
            {
                var quantity = (Quantity)library.statements[0].expression;
                Assert.IsNotNull(quantity.localId);
                Assert.IsNotNull(quantity.locator);
                Assert.AreEqual(1.245671213m, quantity.value);
                Assert.AreEqual("month", quantity.unit);
            }
        }

        [TestMethod]
        public void Quantity_Months()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library QuantityTest version '1.0.0'

                define private Quantity_Literal: 1.245671213 months
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Quantity));
            {
                var quantity = (Quantity)library.statements[0].expression;
                Assert.IsNotNull(quantity.localId);
                Assert.IsNotNull(quantity.locator);
                Assert.AreEqual(1.245671213m, quantity.value);
                Assert.AreEqual("months", quantity.unit);
            }
        }

        [TestMethod]
        public void Quantity_Day()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library QuantityTest version '1.0.0'

                define private Quantity_Literal: 0 day
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Quantity));
            {
                var quantity = (Quantity)library.statements[0].expression;
                Assert.IsNotNull(quantity.localId);
                Assert.IsNotNull(quantity.locator);
                Assert.AreEqual(0m, quantity.value);
                Assert.AreEqual("day", quantity.unit);
            }
        }

        [TestMethod]
        public void Quantity_Days()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library QuantityTest version '1.0.0'

                define private Quantity_Literal: 0 days
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Quantity));
            {
                var quantity = (Quantity)library.statements[0].expression;
                Assert.IsNotNull(quantity.localId);
                Assert.IsNotNull(quantity.locator);
                Assert.AreEqual(0m, quantity.value);
                Assert.AreEqual("days", quantity.unit);
            }
        }

        [TestMethod]
        public void Quantity_Hour()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library QuantityTest version '1.0.0'

                define private Quantity_Literal: 0.0 hour
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Quantity));
            {
                var quantity = (Quantity)library.statements[0].expression;
                Assert.IsNotNull(quantity.localId);
                Assert.IsNotNull(quantity.locator);
                Assert.AreEqual(0m, quantity.value);
                Assert.AreEqual("hour", quantity.unit);
            }
        }

        [TestMethod]
        public void Quantity_Hours()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library QuantityTest version '1.0.0'

                define private Quantity_Literal: 0.0 hours
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Quantity));
            {
                var quantity = (Quantity)library.statements[0].expression;
                Assert.IsNotNull(quantity.localId);
                Assert.IsNotNull(quantity.locator);
                Assert.AreEqual(0m, quantity.value);
                Assert.AreEqual("hours", quantity.unit);
            }
        }

        [TestMethod]
        public void Quantity_Minute()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library QuantityTest version '1.0.0'

                define private Quantity_Literal: 0.25 minute
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Quantity));
            {
                var quantity = (Quantity)library.statements[0].expression;
                Assert.IsNotNull(quantity.localId);
                Assert.IsNotNull(quantity.locator);
                Assert.AreEqual(0.25m, quantity.value);
                Assert.AreEqual("minute", quantity.unit);
            }
        }

        [TestMethod]
        public void Quantity_Minutes()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library QuantityTest version '1.0.0'

                define private Quantity_Literal: 0.25 minutes
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Quantity));
            {
                var quantity = (Quantity)library.statements[0].expression;
                Assert.IsNotNull(quantity.localId);
                Assert.IsNotNull(quantity.locator);
                Assert.AreEqual(0.25m, quantity.value);
                Assert.AreEqual("minutes", quantity.unit);
            }
        }

        [TestMethod]
        public void Quantity_Second()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library QuantityTest version '1.0.0'

                define private Quantity_Literal: 1 second
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Quantity));
            {
                var quantity = (Quantity)library.statements[0].expression;
                Assert.IsNotNull(quantity.localId);
                Assert.IsNotNull(quantity.locator);
                Assert.AreEqual(1m, quantity.value);
                Assert.AreEqual("second", quantity.unit);
            }
        }


        [TestMethod]
        public void Quantity_Seconds()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library QuantityTest version '1.0.0'

                define private Quantity_Literal: 1 seconds
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Quantity));
            {
                var quantity = (Quantity)library.statements[0].expression;
                Assert.IsNotNull(quantity.localId);
                Assert.IsNotNull(quantity.locator);
                Assert.AreEqual(1m, quantity.value);
                Assert.AreEqual("seconds", quantity.unit);
            }
        }

        [TestMethod]
        public void Quantity_Millisecond()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library QuantityTest version '1.0.0'

                define private Quantity_Literal: 2000000 millisecond
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Quantity));
            {
                var quantity = (Quantity)library.statements[0].expression;
                Assert.IsNotNull(quantity.localId);
                Assert.IsNotNull(quantity.locator);
                Assert.AreEqual(2000000m, quantity.value);
                Assert.AreEqual("millisecond", quantity.unit);
            }
        }

        [TestMethod]
        public void Quantity_Milliseconds()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library QuantityTest version '1.0.0'

                define private Quantity_Literal: 2000000 milliseconds
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Quantity));
            {
                var quantity = (Quantity)library.statements[0].expression;
                Assert.IsNotNull(quantity.localId);
                Assert.IsNotNull(quantity.locator);
                Assert.AreEqual(2000000m, quantity.value);
                Assert.AreEqual("milliseconds", quantity.unit);
            }
        }

        [TestMethod]
        public void Quantity_That_A_Net_Decimal_Cannot_Hold_Is_A_Located_Error_And_The_Library_Translates()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library Q version '1.0.0'

                define Q: 123456789012345678901234567890.0 'mg'
                define R: 1 'mg'
                """, "Quantity values must be representable exactly: *");

            var error = library.GetErrors().Should().ContainSingle().Subject;
            (error.startLine, error.startChar, error.endLine, error.endChar).Should().Be((3, 11, 3, 47));

            var quantity = library.ShouldDefine<ExpressionDef>("Q").expression.Should().BeOfType<Quantity>().Subject;
            quantity.valueSpecified.Should().BeFalse();
            quantity.resultTypeName.Name.Should().Be($"{{{SystemUri}}}Quantity");
            library.ShouldDefine<ExpressionDef>("R").expression.Should().BeOfType<Quantity>()
                   .Which.value.Should().Be(1m);
        }

        [DataTestMethod]
        [DataRow("79228162514264337593543950335")]       // decimal.MaxValue
        [DataRow("0.0000000000000000000000000001")]      // 28 digits after the decimal point
        [DataRow("1.0000000000000000000000000000000")]   // trailing zeros do not count
        [DataRow("000000000012345678901234567890.12345678")] // leading zeros do not count
        public void Quantity_That_A_Net_Decimal_Holds_Exactly_Translates(string value)
        {
            var library = CreateCqlToolkit().MakeLibrary($"""
                library QuantityDigits version '1.0.0'

                define private Quantity_Literal: {value} 'mg'
                """);
            var quantity = library.statements.Single().expression.Should().BeOfType<Quantity>().Subject;
            quantity.valueSpecified.Should().BeTrue();
            quantity.value.Should().Be(decimal.Parse(value, CultureInfo.InvariantCulture));
            quantity.unit.Should().Be("mg");
        }

        [DataTestMethod]
        [DataRow("-123456789012345678901234567890 'mg'")]
        [DataRow("(@2020-01-01 - 123456789012345678901234567890 days) before @2020-01-02")]
        [DynamicData(nameof(OverflowOnEveryPath), DynamicDataSourceType.Method)]
        public void Quantity_That_A_Net_Decimal_Cannot_Hold_Is_An_Error_Wherever_It_Appears(string expression)
        {
            var library = CreateCqlToolkit().MakeLibrary($"""
                library QuantityDigits version '1.0.0'

                define private Quantity_Expression: {expression}
                """, "Quantity values must be representable exactly: *");

            var error = library.GetErrors().Should().ContainSingle().Subject;
            // The error is at the number, and at its sign when it has one.
            var line = $"define private Quantity_Expression: {expression}";
            var index = line.IndexOf("123456789012345678901234567890", StringComparison.Ordinal);
            if (line[index - 1] == '-')
                index--;
            (error.startLine, error.startChar).Should().Be((3, index + 1));
        }

        [DataTestMethod]
        [DataRow("0.123456789", "Quantity values with more than 8 digits after the decimal point*")]
        [DataRow("100000000000000000000", "Quantity values greater than 99999999999999999999.99999999 in magnitude*")]
        [DataRow("10000000000000000000000000000.00000000", "Quantity values greater than 99999999999999999999.99999999 in magnitude*")]
        public void Quantity_Beyond_The_Specification_Translates_With_A_Warning(string value, string warning)
        {
            var library = CreateCqlToolkit().MakeLibrary($"""
                library QuantityRange version '1.0.0'

                define private Quantity_Literal: {value} 'mg'
                """);
            var error = library.GetErrors().Should().ContainSingle().Subject;
            error.errorSeverity.Should().Be(ErrorSeverity.warning);
            error.message.Should().Match(warning);
            library.statements.Single().expression.Should().BeOfType<Quantity>()
                   .Which.value.Should().Be(decimal.Parse(value, CultureInfo.InvariantCulture));
        }

        [DataTestMethod]
        [DataRow("0.12345678")]
        [DataRow("1.000000000")] // trailing zeros do not change the value
        [DataRow("99999999999999999999.99999999")] // the specification maximum
        public void Quantity_Within_The_Specification_Has_No_Warning(string value)
        {
            CreateCqlToolkit().MakeLibrary($"""
                library QuantityRange version '1.0.0'

                define private Quantity_Literal: {value} 'mg'
                """).GetErrors().Should().BeEmpty();
        }

        [TestMethod]
        public void A_Quantity_Offset_Is_Parsed_Independently_Of_The_Current_Culture()
        {
            // In nl-NL the '.' is the group separator, so a culture-dependent parse reads 1.5 as 15.
            var culture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-NL");
                var library = CreateCqlToolkit().MakeLibrary("""
                    library QuantityOffset version '1.0.0'

                    define private Offset: @2020-01-01 1.5 days before @2020-01-02
                    """);

                var quantities = new List<Quantity>();
                new ElmTreeWalker(node =>
                {
                    if (node is Quantity q)
                        quantities.Add(q);
                    return false;
                }).Start(library);
                quantities.Should().ContainSingle().Which.value.Should().Be(1.5m);
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        }

        // Every path that turns a quantity into ELM, with {0} where the quantity goes.
        private static readonly string[] QuantityPaths =
        [
            "{0}",                                                     // a quantity literal
            "{0} : 1 'mg'",                                            // the numerator of a ratio
            "1 'mg' : {0}",                                            // the denominator of a ratio
            "@2020-01-01T00:00 within {0} of @2020-01-02T00:00",       // a within phrase
            "@2020-01-01T00:00 {0} before @2020-01-02T00:00",          // a quantity offset
            "@2020-01-01T00:00 {0} or more after @2020-01-02T00:00",   // a quantity offset with a relative qualifier
            "@2020-01-01T00:00 less than {0} before @2020-01-02T00:00", // a quantity offset with an exclusive qualifier
            "({{ 1 'mg' }}) X aggregate A starting {0}: A",            // the starting value of an aggregate
        ];

        private static IEnumerable<object[]> QuantityPathsAndTexts() =>
            from path in QuantityPaths
            from quantity in new (string Text, decimal Value, string Unit)[] { ("3 days", 3m, "days"), ("3 'd'", 3m, "d"), ("1.5 'h'", 1.5m, "h") }
            select new object[] { path, quantity.Text, quantity.Value, quantity.Unit };

        private static IEnumerable<object[]> OverflowOnEveryPath() =>
            from path in QuantityPaths
            select new object[] { string.Format(CultureInfo.InvariantCulture, path, "123456789012345678901234567890 'h'") };

        private const string QuantityDefinitionPrefix = "define private Quantity_Expression: ";

        /// <summary>
        /// Translates <paramref name="expression"/> as the only definition of a library, on line 3, and returns the one
        /// quantity located where <paramref name="quantityText"/> starts in it, with the column it starts at.
        /// </summary>
        private (Quantity Quantity, int Column) TranslateAndFindQuantity(string expression, string quantityText)
        {
            var library = CreateCqlToolkit().MakeLibrary($"""
                library QuantityPaths version '1.0.0'

                {QuantityDefinitionPrefix}{expression}
                """);

            var column = (QuantityDefinitionPrefix + expression).IndexOf(quantityText, StringComparison.Ordinal) + 1;
            // A within phrase uses its one quantity for both bounds of the interval, so it is met twice.
            var quantities = new HashSet<Quantity>(ReferenceEqualityComparer.Instance);
            new ElmTreeWalker(node =>
            {
                // A locator of one character has no range: 3:12 rather than 3:12-3:12.
                if (node is Quantity q && (q.locator == $"3:{column}" || q.locator?.StartsWith($"3:{column}-", StringComparison.Ordinal) == true))
                    quantities.Add(q);
                return false;
            }).Start(library);
            return (quantities.Should().ContainSingle().Subject, column);
        }

        [DataTestMethod]
        [DynamicData(nameof(QuantityPathsAndTexts), DynamicDataSourceType.Method)]
        public void A_Quantity_Is_The_Same_ELM_On_Every_Path(string path, string text, decimal value, string unit)
        {
            var expression = string.Format(CultureInfo.InvariantCulture, path, text);

            // In nl-NL the '.' is the group separator, so a culture-dependent parse reads 1.5 as 15.
            var culture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-NL");
                var (quantity, column) = TranslateAndFindQuantity(expression, text);
                quantity.valueSpecified.Should().BeTrue();
                quantity.value.Should().Be(value);
                quantity.unit.Should().Be(unit);
                quantity.localId.Should().NotBeNullOrEmpty();
                quantity.locator.Should().Be($"3:{column}-3:{column + text.Length - 1}");
                quantity.resultTypeName.Name.Should().Be($"{{{SystemUri}}}Quantity");
                quantity.annotation.Should().BeNullOrEmpty();
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        }

        [DataTestMethod]
        [DataRow("@2020-01-01 within 3 of @2020-01-02", "3")]
        [DataRow("@2020-01-01T00:00 properly within 3 of @2020-01-02T00:00", "3")]
        [DataRow("@T10:00 within 3 of @T11:00", "3")]
        [DataRow("@2020-01-01 within 3 of Interval[@2020-01-02, @2020-01-03]", "3")]
        [DataRow("@2020-01-01 3 before @2020-01-02", "3")]
        [DataRow("@2020-01-01 3 or more after @2020-01-02", "3")]
        [DataRow("@2020-01-01 more than 3 before @2020-01-02", "3")]
        [DataRow("@2020-01-01 3 or less after @2020-01-02", "3")]
        [DataRow("@2020-01-01 less than 3 before @2020-01-02", "3")]
        [DataRow("@2020-01-01 3 '1' before @2020-01-02", "3 '1'")] // the default unit written out
        public void A_Date_Or_Time_Moved_By_A_Quantity_Of_The_Default_Unit_Is_A_Located_Error(string expression, string quantityText)
        {
            // A quantity without a unit has the default unit '1' (CQL 1.5.3, Appendix B, Types, "Quantity"), which a
            // date or time cannot be moved by, so it is reported rather than left to fail at run time.
            var library = CreateCqlToolkit().MakeLibrary($"""
                library QuantityPaths version '1.0.0'

                {QuantityDefinitionPrefix}{expression}
                """, "A date or time cannot be moved by the quantity 3 '1'; give it a temporal unit, such as 3 days.");

            var error = library.GetErrors().Should().ContainSingle().Subject;
            var column = (QuantityDefinitionPrefix + expression).IndexOf(" " + quantityText + " ", StringComparison.Ordinal) + 2;
            (error.startLine, error.startChar, error.endChar).Should().Be((3, column, column + quantityText.Length - 1));
        }

        [DataTestMethod]
        [DataRow("5 within 3 of 4")]
        [DataRow("5 properly within 3 of 4")]
        [DataRow("5.0 within 3 of 4.0")]
        [DataRow("5 within 3 of Interval[1, 4]")]
        [DataRow("5 3 or less before 6")]
        [DataRow("5 less than 3 after 6")]
        public void A_Number_Moved_By_A_Quantity_Without_A_Unit_Has_The_Default_Unit(string expression)
        {
            // CQL 1.5.3, Appendix B, Types, "Quantity": a quantity without a unit has the default UCUM unit '1', by which
            // a number, converted to a quantity, can be moved.
            var (quantity, _) = TranslateAndFindQuantity(expression, "3");
            quantity.unit.Should().Be("1");
            quantity.value.Should().Be(3m);
        }

        [DataTestMethod]
        [DataRow("1:128", "1")]   // the numerator of a ratio
        [DataRow("1 'mg':128", "128")] // the denominator of a ratio
        public void A_Ratio_Quantity_Without_A_Unit_Has_The_Default_Unit(string expression, string quantityText)
        {
            // CQL 1.5.3, Appendix B, Types, "Quantity": a quantity without a unit has the default UCUM unit '1'.
            var (quantity, _) = TranslateAndFindQuantity(expression, quantityText);
            quantity.unit.Should().Be("1");
        }

        [TestMethod]
        public void Without_ValidateLiterals_A_Quantity_Gets_No_Warning_But_Still_The_Error()
        {
            CreateCqlToolkit(ValidateLiterals: false).MakeLibrary("""
                library QuantityUnchecked version '1.0.0'

                define private Scale: 0.123456789 'mg'
                define private Range: 100000000000000000000 'mg'
                """).GetErrors().Should().BeEmpty();

            CreateCqlToolkit(ValidateLiterals: false).MakeLibrary("""
                library QuantityUncheckedError version '1.0.0'

                define private Quantity_Literal: 123456789012345678901234567890 'mg'
                """, "Quantity values must be representable exactly: *");
        }

        #endregion

        [TestMethod]
        public void Ratio_Literal()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library RatioTest version '1.0.0'

                define private Ratio_Literal:  6 'gm' : 10 'cm3'
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(Ratio));
            {
                var ratio = (Ratio)library.statements[0].expression;
                Assert.IsNotNull(ratio.localId);
                Assert.IsNotNull(ratio.locator);
                Assert.IsNotNull(ratio.numerator);
                Assert.AreEqual(6, ratio.numerator.value);
                Assert.AreEqual("gm", ratio.numerator.unit);
                Assert.IsNotNull(ratio.denominator);
                Assert.AreEqual(10, ratio.denominator.value);
                Assert.AreEqual("cm3", ratio.denominator.unit);
            }
        }

        [TestMethod]
        public void Ceiling_1D()
        {
            var input = CreateCqlToolkit().MakeLibraryFromExpression("Ceiling(1.0)");
            var ceiling = input.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Ceiling>();
            var output = CreateCqlToolkit().MakeLibraryFromExpression("1");
            var literal = output.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Literal>();
            // var context = FhirCqlContext.ForBundle();
            var equalsOverload = InvocationBuilder.MatchSignature(SystemLibrary.Equal, ceiling, literal);
            equalsOverload.Compatible.Should().BeTrue();
            var invokeEquals = InvocationBuilder.Invoke(equalsOverload, null);
            invokeEquals.GetErrors().Should().BeEmpty();
            var equalsCall = Run(invokeEquals, input);
            Assert.AreEqual(true, equalsCall);
        }

        [TestMethod]
        public void DateErrors()
        {
            CreateCqlToolkit().MakeLibrary("""
                library DateErrors version '1.0.0'

                define private Date_Literal: @2026-13-45
                """, "Unparseable date literal '2026-13-45'.");

            CreateCqlToolkit().MakeLibrary("""
                library DateTimeErrors version '1.0.0'

                define private DateTime_Literal: @2026-13-45T10:00:00.000Z
                """, "Unparseable date/time literal '2026-13-45T10:00:00.000Z'.");
        }

        // Table 5-H bounds the hour to [0, 23], the minute and second to [0, 59], and the timezone offset to
        // [-13.00, 14.00].
        [TestMethod]
        [DataRow("2026-01-01T25:00:00.000Z", DisplayName = "Hour 25")]
        [DataRow("2026-01-01T10:61:00.000Z", DisplayName = "Minute 61")]
        [DataRow("2026-01-01T10:00:60.000Z", DisplayName = "Second 60")]
        [DataRow("2026-01-01T10:00:00.000+15:00", DisplayName = "Offset +15:00")]
        [DataRow("2026-01-01T10:00:00.000+14:30", DisplayName = "Offset +14:30")]
        [DataRow("2026-01-01T10:00:00.000-13:30", DisplayName = "Offset -13:30")]
        public void DateTimeErrors_OutOfRangeTime(string literal) =>
            CreateCqlToolkit().MakeLibrary($"""
                library DateTimeErrors version '1.0.0'

                define private DateTime_Literal: @{literal}
                """, $"Unparseable date/time literal '{literal}'.");

        [TestMethod]
        [DataRow("2026-01-01T10:00:00.000+14:00", DisplayName = "Offset +14:00")]
        [DataRow("2026-01-01T10:00:00.000-13:00", DisplayName = "Offset -13:00")]
        public void DateTime_Literal_OffsetAtTheBoundOfItsRange(string literal) =>
            CreateCqlToolkit().MakeLibrary($"""
                library DateTimeOffsets version '1.0.0'

                define private DateTime_Literal: @{literal}
                """);

        // The conformance suite's TimeUpperBoundHours, TimeUpperBoundMinutes and TimeUpperBoundSeconds cases.
        [TestMethod]
        [DataRow("24:59:59.999", DisplayName = "Hour 24")]
        [DataRow("23:60:59.999", DisplayName = "Minute 60")]
        [DataRow("23:59:60.999", DisplayName = "Second 60")]
        public void TimeErrors_OutOfRangeTime(string literal) =>
            CreateCqlToolkit().MakeLibrary($"""
                library TimeErrors version '1.0.0'

                define private Time_Literal: @T{literal}
                """, $"Unparseable time literal '{literal}'.");
    }
}
