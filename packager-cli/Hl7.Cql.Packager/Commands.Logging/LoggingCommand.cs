/*
 * Copyright(c) 2024, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.Packager.Commands.Logging;

[UsedImplicitly]
public record LoggingCommand(
    bool? LogAppend,
    LogLevel? ConsoleLogLevel,
    LogLevel? FileLogLevel,
    FileInfo? LogFile) {

    private static readonly Option<bool> LogAppendOption =
        Option<bool>(
            "--log-append",
            """
            Append to existing log file, instead of clearing
            """);

    private static readonly Option<LogLevel?> ConsoleLogLevelOption =
        Option<LogLevel?>(
            "--console-log-level",
            """
            The minimum log level to output to the console
            """);

    private static readonly Option<LogLevel> FileLogLevelOption =
        Option<LogLevel>(
            "--file-log-level",
            """
            The minimum log level to output to file
            """);

    private static readonly Option<FileInfo?> LogFileOption =
        Option<FileInfo?>(
            "--log-file",
            """
            The path of the log file. If not specified, no file logging is performed.
            """);

    public static readonly Option[] Options =
    [
        LogAppendOption,
        ConsoleLogLevelOption,
        FileLogLevelOption,
        LogFileOption,
    ];

    internal static LoggingCommand Bind(ParseResult parseResult) =>
        new(
            LogAppend: parseResult.GetValueIfGiven(LogAppendOption),
            ConsoleLogLevel: parseResult.GetValue(ConsoleLogLevelOption),
            FileLogLevel: parseResult.GetValueIfGiven(FileLogLevelOption),
            LogFile: parseResult.GetValue(LogFileOption));

    public IEnumerable<(object? value, string[] sectionPath)> GetConfigMapping() =>
    [
        (LogAppend, [LoggingOptions.ConfigSection, nameof(LoggingOptions.Append)]),
        (ConsoleLogLevel, [LoggingOptions.ConfigSection, nameof(LoggingOptions.ConsoleLogLevel)]),
        (FileLogLevel, [LoggingOptions.ConfigSection, nameof(LoggingOptions.FileLogLevel)]),
        (LogFile, [LoggingOptions.ConfigSection, nameof(LoggingOptions.LogFile)]),
    ];
}