/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CodeGeneration.NET;
using Hl7.Cql.CodeGeneration.NET.Toolkit;
using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.CqlToElm.Toolkit.Extensions;
using Hl7.Cql.Exceptions;
using Hl7.Cql.Fhir;
using Hl7.Cql.Invocation.Toolkit;
using Hl7.Cql.Invocation.Toolkit.Extensions;
using Hl7.Cql.Packaging.Toolkit.Extensions;
using Hl7.Cql.Toolkit;
using Microsoft.Extensions.Logging;

namespace CqlSdkExamples;

partial class Program
{
    void InvokingFromAllFhirResourcesInDirectory()
    {
        // This example first packages CQL libraries into FHIR resources,
        // then loads the packaged resources and invokes them.

        var enableDebugging = true; // Try stepping through InvokeLibraryDefinition during debugging
        var ignoreErrors = true;    // This ignores errors and tries to continue processing other definitions

        SetCurrentDirectory(Path.Combine(InitialCurrentDirectory, "400 Invoke from all FHIR Resources in Directory"));

        var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());

        // Add CQL libraries from directory
        var cqlDirectory = new DirectoryInfo("input/cql");
        var cqlToolkit = new CqlToolkit(loggerFactory);
        if (ignoreErrors)
            cqlToolkit = cqlToolkit.SetIgnoreEnumerationExceptions();
        cqlToolkit.AddCqlLibrariesFromDirectory(cqlDirectory);

        // Package into FHIR Resources (Translate CQL to ELM, then compile ELM to C# and DLLs)
        var packagingToolkit = cqlToolkit.PackageToFhirResources(
            elmToolkitConfig: enableDebugging ? new ElmToolkitConfig(DebugSymbolsFormat.Embedded) : null);

        // Save packaged resources
        packagingToolkit.SaveFhirResourcesToDirectory(new DirectoryInfo("output/fhir"));

        // Open Explorer to the output directory
        OpenOutputInExplorer();

        // Load the packaged resources
        var invocationToolkit = new InvocationToolkit();
        if (ignoreErrors)
            invocationToolkit = invocationToolkit.SetIgnoreEnumerationExceptions();
        invocationToolkit = invocationToolkit.AddAssemblyBinariesInFhirLibrariesFromDirectory(new DirectoryInfo("output/fhir"));

        using var librarySetInvoker = invocationToolkit.CreateLibrarySetInvoker();

        var cqlContext = FhirCqlContext.WithDataSource();

        // One of the input libraries calls Message with severity Error, which stops the evaluation of its
        // definition by default. Recording such messages lets every definition return its result, and the
        // messages are listed below.
        cqlContext.RecordMessageErrors = true;

        List<(DefinitionInvoker DefinitionInvoker, Exception Exception)> errors = new List<(DefinitionInvoker DefinitionInvoker, Exception Exception)>();

        var results = librarySetInvoker
                      .SelectExpressions()
                      .ToList()
                      .SelectResults(
                          cqlContext,
                          selectResultsOptions:new SelectResultsOptions(
                              InvocationExceptionCallback: (definition, exception, _) => errors.Add((definition,exception))))
                      .ToList();

        // Two definitions of the input select an interval that is not valid, which the specification makes a
        // run-time error. The CQL signals such an error itself: it is an ICqlEvaluationError.
        string[] definitionsThatSignalAnError = ["Interval.InvalidIntegerInterval", "Interval.InvalidIntegerIntervalA"];
        var signalled = errors
                        .Where(error => error.Exception is CqlException { Error: ICqlEvaluationError }
                                        && definitionsThatSignalAnError.Contains(error.DefinitionInvoker.DefinitionName))
                        .ToList();
        var failed = errors.Except(signalled).ToList();

        if (signalled.Count > 0)
        {
            Console.WriteLine($"There were {signalled.Count} definition(s) that signalled an error, as their CQL intends:");
            foreach (var (definitionInvoker, exception) in signalled)
                Console.WriteLine($"- {definitionInvoker.LibraryIdentifier} '{definitionInvoker.DefinitionName}': {exception.Message}");
        }

        if (failed.Count > 0)
        {
            Console.WriteLine($"There were {failed.Count} definition result(s) that failed:");
            foreach (var (definitionInvoker, exception) in failed)
                Console.WriteLine($"- {definitionInvoker.LibraryIdentifier} '{definitionInvoker.DefinitionName}': {exception.Message}");

            // A failed definition makes the run fail, so a script running the examples can tell.
            Environment.ExitCode = 1;
        }

        if (cqlContext.HasMessageErrors)
        {
            Console.WriteLine("The CQL reported these messages of severity Error:");
            foreach (var messageError in cqlContext.MessageErrors)
                Console.WriteLine($"- {messageError.GetMessage()}");
        }

        Console.WriteLine($"There were {results.Count} definition result(s) that succeeded.");
    }
}
