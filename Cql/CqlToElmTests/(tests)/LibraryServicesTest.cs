/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// The services that convert expressions depend on the models a library uses, so they exist only per library.
    /// </summary>
    [TestClass]
    public class LibraryServicesTest : Base
    {
        [TestMethod]
        [DataRow(typeof(CoercionProvider))]
        [DataRow(typeof(ElmFactory))]
        [DataRow(typeof(InvocationBuilder))]
        public void A_Service_That_Belongs_To_A_Library_Is_Not_Registered(Type service) =>
            CreateCqlToolkit().ServiceProvider.GetService(service).Should().BeNull();
    }
}
