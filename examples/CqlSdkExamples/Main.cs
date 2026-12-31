/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

// Usage: CqlSdkExamples [<example code>] [--no-explorer]
// --no-explorer stops the examples from opening Windows Explorer on their output folders.
var openExplorer = !args.Contains("--no-explorer", StringComparer.OrdinalIgnoreCase);
var code = args.FirstOrDefault(arg => !arg.StartsWith("--", StringComparison.Ordinal));

new CqlSdkExamples.Program { OpenExplorer = openExplorer }.PickExample(code);
