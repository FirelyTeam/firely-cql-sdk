/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.Packager;

/// <summary>
/// Where a command writes what it prints: the output and error writers of the command-line invocation.
/// </summary>
internal sealed record PackagerConsole(TextWriter Out, TextWriter Error)
{
    public static PackagerConsole From(ParseResult parseResult) =>
        new(parseResult.InvocationConfiguration.Output, parseResult.InvocationConfiguration.Error);
}
