/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Builtin;
using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.CqlToElm.Toolkit.Extensions;
using Hl7.Cql.Elm;
using Expression = Hl7.Cql.Elm.Expression;

namespace Hl7.Cql.CqlToElm.Test;

internal static class CqlToolkitTestExtensions
{
    private static TService GetCqlRequiredService<TService>(this CqlToolkit cqlToolkit) where TService : notnull =>
        cqlToolkit.ServiceProvider.GetRequiredService<TService>();

    public static CqlToElmConverter GetCqlToElmConverter(this CqlToolkit cqlToolkit) =>
        cqlToolkit.GetCqlRequiredService<CqlToElmConverter>();

    /// <summary>
    /// A coercion provider that belongs to no library, so it takes the conversions of every model.
    /// </summary>
    public static CoercionProvider GetCoercionProvider(this CqlToolkit cqlToolkit) =>
        ActivatorUtilities.CreateInstance<CoercionProvider>(cqlToolkit.ServiceProvider);

    public static ElmFactory GetElmFactory(this CqlToolkit cqlToolkit) =>
        new(cqlToolkit.GetCoercionProvider(), cqlToolkit.GetMessageProvider());

    public static MessageProvider GetMessageProvider(this CqlToolkit cqlToolkit) =>
        cqlToolkit.GetCqlRequiredService<MessageProvider>();

    public static InvocationBuilder GetInvocationBuilder(this CqlToolkit cqlToolkit)
    {
        var elmFactory = cqlToolkit.GetElmFactory();
        return new(cqlToolkit.GetCqlRequiredService<IModelProvider>(), elmFactory.CoercionProvider, elmFactory, cqlToolkit.GetMessageProvider());
    }

    public static SystemLibrary GetSystemLibrary(this CqlToolkit cqlToolkit) =>
        cqlToolkit.GetCqlRequiredService<SystemLibrary>();

    private static CqlLibraryString FHIRHelpers { get; } = CqlLibraryString.Parse(File.ReadAllText(Path.Combine("Input", "FHIRHelpers-4.0.1.cql")));

    public static CqlToolkit AddFHIRHelpers(this CqlToolkit cqlToolkit) => cqlToolkit.AddCqlLibraries(FHIRHelpers);

    public static Library MakeLibrary(
        this CqlToolkit cqlToolkit,
        string cql,
        params string[] expectedErrors)
    {
        var cqlLibraryString = CqlLibraryString.Parse(cql);

        var library = cqlToolkit
                      .AddCqlLibraries(cqlLibraryString)
                      .TranslateToElm()
                      .ArtifactsById[cqlLibraryString]
                      .ResultElmLibrary!;

        if (expectedErrors.Any())
            library.ShouldReportError(expectedErrors);
        else
            library.ShouldSucceed();

        return library;
    }

    /// <summary>
    /// Translates the libraries with one <see cref="CqlToolkit.TranslateToElm"/> call and returns their ELM in the given
    /// order, with any errors.
    /// </summary>
    public static Library[] MakeLibraries(this CqlToolkit cqlToolkit, params string[] cqls)
    {
        var cqlLibraryStrings = cqls.Select(CqlLibraryString.Parse).ToArray();
        var artifactsById = cqlToolkit
                            .AddCqlLibraries(cqlLibraryStrings)
                            .TranslateToElm()
                            .ArtifactsById;
        return [.. cqlLibraryStrings.Select(cql => artifactsById[cql].ResultElmLibrary!)];
    }

    public static Library MakeLibraryFromExpression(
        this CqlToolkit cqlToolkit,
        string expression,
        string[]? expectedErrors = null,
        [System.Runtime.CompilerServices.CallerMemberName] string memberName = "")
    {
        string libName = string.Concat($"{memberName}{Random.Shared.Next()}{Environment.TickCount64}"
                                       .ToCharArray()
                                       .Where(Char.IsAsciiLetterOrDigit));

        string cql = $"""
                      library "{libName}" version '1.0.0'

                      define private "{memberName}": {expression}
                      """;
        var lib = cqlToolkit.MakeLibrary(cql, expectedErrors ?? []);
        return lib;
    }

    public static Expression Expression(
        this CqlToolkit cqlToolkit,
        string expression,
        [System.Runtime.CompilerServices.CallerMemberName]
        string memberName = "")
    {
        return cqlToolkit.MakeLibraryFromExpression(expression, memberName: memberName).statements[0].expression;
    }
}
