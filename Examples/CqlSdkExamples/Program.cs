/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Diagnostics;
using Hl7.Cql.Runtime.IO;

namespace CqlSdkExamples;

internal partial class Program
{
    public void PickExample(string? code)
    {
        // <codegen-switch>
        switch (code)
        {
            case "000": RunAll(); return;
            case "210": LoadCqlFromDirSaveElmToDir(); return;
            case "220": LoadElmFromDirSaveCSharpDllAndPdbToDir(); return;
            case "221": LoadCqlFromDemoDirSaveCSharpToDir(); return;
            case "222": LoadElmFromDirWithCSharpNamespaceSaveCSharpToDir(); return;
            case "230": PackageCqlElmCSharpAndDllFromDirsSaveFhirResourcesToDir(); return;
            case "240": PackageViaCqlAndElmToolkitsSaveFhirResourcesToDir(); return;
            case "241": PackageWithElmOnlyDependencySaveFhirResourcesToDir(); return;
            case "250": PackageViaCqlToolkitsSaveFhirResourcesToDir(); return;
            case "251": PackageInclDebugSymbolsViaCqlToolkitsSaveFhirResourcesToDir(); return;
            case "310": InvokingCqlHelloWorld(); return;
            case "320": InvokingCqlHelloWorldWithParameter(); return;
            case "330": InvokingCqlHelloWorldWithFunctionArgument(); return;
            case "340": CachingExample(); return;
            case "350": PoolingLibrarySetInvokers(); return;
            case "400": InvokingFromAllFhirResourcesInDirectory(); return;
            case "410": InvokingFromFhirResourceAndDependenciesInDirectory(); return;
            case "420": CheckAssembliesInFhirResourcesBeforeInvoking(); return;
            case "500": ExtendingFunctionalityLogLibraryStatements(); return;
        }
        // </codegen-switch>
    }

    /// <summary>
    /// Whether an example opens Windows Explorer on the folder it wrote its output to.
    /// The command-line argument <c>--no-explorer</c> turns it off.
    /// </summary>
    public bool OpenExplorer { get; init; } = true;

    private void OpenOutputInExplorer()
    {
        if (OpenExplorer)
            _ = Process.Start("explorer.exe", "output");
    }

    private void SetCurrentDirectory(string path)
    {
        DirectoryPreparationStrategy.CreateIfNotExists(new DirectoryInfo(path));
        Environment.CurrentDirectory = path;
    }

    private static readonly string InitialCurrentDirectory = Environment.CurrentDirectory;

    // The BCSEHEDISMY2022 demo measure and the libraries it includes, as CQL and ELM, under input/ in
    // the directory the examples start in: the project folder, or the output directory, which gets a copy.
    private static readonly string DemoInputDirectory = Path.Combine(InitialCurrentDirectory, "input", "Demo");
}
