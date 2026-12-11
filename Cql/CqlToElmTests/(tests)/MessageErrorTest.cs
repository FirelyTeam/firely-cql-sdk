/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Fhir;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// The CQL <c>Message</c> operator with severity <c>Error</c>, from CQL text to the evaluated result: the error
    /// is recorded on the context and the source is returned (spec §9.B, Message).
    /// </summary>
    [TestClass]
    public class MessageErrorTest : Base
    {
        private static (object? Result, Hl7.Cql.Runtime.CqlContext Context) Evaluate(string expression)
        {
            var library = CreateCqlToolkit().MakeLibrary($"""
                library MessageErrorTest version '1.0.0'

                define private Subject: {expression}
                """);
            var context = FhirCqlContext.ForBundle();
            var result = Run(library.statements![0].expression, CreateTempLibrary(), context);
            return (result, context);
        }

        [TestMethod]
        public void Error_IsRecorded_AndSourceIsReturned()
        {
            var (result, context) = Evaluate("Message(3 + 1, true, '400', 'Error', 'This is an error!')");

            Assert.AreEqual(4, result);
            var error = context.MessageErrors.Single();
            Assert.AreEqual("400", error.Code);
            Assert.AreEqual("This is an error!", error.Message);
            Assert.AreEqual(4, error.Source);
        }

        [TestMethod]
        public void Error_InsideAnExpression_DoesNotInterruptIt()
        {
            var (result, context) = Evaluate("Message(3 + 1, true, '400', 'Error', 'This is an error!') + 1");

            Assert.AreEqual(5, result);
            Assert.IsTrue(context.HasMessageErrors);
        }

        [TestMethod]
        public void Error_WithLowercaseSeverity_IsRecorded()
        {
            var (_, context) = Evaluate("Message(1, true, '400', 'error', 'lowercase')");

            Assert.AreEqual("400", context.MessageErrors.Single().Code);
        }

        [TestMethod]
        [DataRow("Message(5, false, '400', 'Error', 'not raised')")]
        [DataRow("Message(1, null as Boolean, '400', 'Error', 'not raised')")]
        [DataRow("Message(2, true, '200', 'Warning', 'You have been warned!')")]
        [DataRow("Message(1, true, '100', 'Message', 'Test Message')")]
        public void NoError_IsRecorded(string expression)
        {
            var (_, context) = Evaluate(expression);

            Assert.IsFalse(context.HasMessageErrors);
        }

        [TestMethod]
        public void Error_InAQuery_IsRecordedPerElementThatReachesIt()
        {
            var (result, context) = Evaluate(
                "({ 1, 2, 3 }) X return if X > 1 then Message(X, true, 'big', 'Error', 'too big') else X");

            CollectionAssert.AreEqual(new int?[] { 1, 2, 3 }, ((IEnumerable<int?>)result!).ToArray());
            CollectionAssert.AreEqual(
                new object?[] { 2, 3 },
                context.MessageErrors.Select(e => e.Source).ToArray());
        }

        [TestMethod]
        public void Error_InASortKey_IsReportedWhenTheResultIsRead()
        {
            var (result, context) = Evaluate(
                "({ 3, 1, 2 }) N sort by Message($this, $this > 2, 'big', 'Error', 'too big')");

            Assert.IsFalse(context.HasMessageErrors, "the sort key is computed when the result is read");
            var sorted = ((IEnumerable<int?>)result!).ToArray();

            CollectionAssert.AreEqual(new int?[] { 1, 2, 3 }, sorted);
            Assert.AreEqual("big", context.MessageErrors.Single().Code);
        }

        [TestMethod]
        public void Error_InABranchNotTaken_IsNotRecorded()
        {
            var (result, context) = Evaluate(
                "if 1 = 1 then 7 else Message(8, true, '400', 'Error', 'not reached')");

            Assert.AreEqual(7, result);
            Assert.IsFalse(context.HasMessageErrors);
        }
    }
}
