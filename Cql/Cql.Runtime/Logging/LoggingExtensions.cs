/*
 * Copyright (c) 2023, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Operators;
using Hl7.Cql.Runtime;

namespace Hl7.Cql.Logging
{
    /// <summary>
    /// An extension class for adding logging on a <see cref="CqlContext"/>
    /// </summary>
    [UsedImplicitly]
    public static class LoggingExtensions
    {
        /// <summary>
        /// Adds functionality to a context to direct log messages to the given logger.
        /// </summary>
        [UsedImplicitly]
        public static CqlContext AddMessageLogging(this CqlContext ctx, ILogger logger)
        {
            ctx.MessageReceived += (sender, args) =>
            {
                var level = Level(args);
                logger.Log(level, new EventId(default, args.Code), args.Message, args.Source);
            };

            return ctx;
        }

        // §9.B Message: the severity is one of Trace, Message, Warning or Error. CQL compares strings exactly, but a
        // host should not lose a message to its case, so the names are matched ignoring case. Information and Debug
        // are not CQL severities and are kept for messages a host raises itself.
        private static LogLevel Level(MessageEventArgs args) =>
            args.Severity?.ToLowerInvariant() switch
            {
                "error" => LogLevel.Error,
                "warning" => LogLevel.Warning,
                "message" or "information" => LogLevel.Information,
                "debug" => LogLevel.Debug,
                "trace" => LogLevel.Trace,
                _ => LogLevel.None,
            };
    }
}