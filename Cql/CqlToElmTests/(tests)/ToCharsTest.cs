/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// ToChars, CQL 1.5.3 logical specification, Type Operators, translated and evaluated end to end.
    /// </summary>
    [TestClass]
    public class ToCharsTest : Base
    {
        [TestMethod]
        [DataRow("ToChars('abc123')", new[] { "a", "b", "c", "1", "2", "3" })]
        [DataRow("ToChars('a b')", new[] { "a", " ", "b" })]
        [DataRow("ToChars('é')", new[] { "é" })]
        [DataRow("ToChars('')", new string[0])]
        public void ToChars_gives_one_string_for_each_character(string expression, string[] expected) =>
            Evaluate(expression).Should().Equal(expected);

        [TestMethod]
        [DataRow("ToChars(null)")]
        [DataRow("ToChars(null as String)")]
        public void ToChars_of_null_is_null(string expression) =>
            Evaluate(expression).Should().BeNull();

        [TestMethod]
        public void ToChars_composes_with_list_operators()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("Count(ToChars('hello'))");
            Run<int?>(lib.statements[0].expression, lib).Should().Be(5);
        }

        /// <summary>
        /// Translates <paramref name="expression"/>, checks it becomes a ToChars node with a List&lt;String&gt;
        /// result, and evaluates it.
        /// </summary>
        private static IEnumerable<string>? Evaluate(string expression)
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(expression);
            lib.Should().NotBeNull();
            lib.statements.Should().ContainSingle();
            var node = lib.statements[0].expression;
            node.Should().BeOfType<ToChars>();
            node.Should().HaveType(SystemTypes.StringType.ToListType());
            return Run<IEnumerable<string>?>(node, lib);
        }
    }
}
