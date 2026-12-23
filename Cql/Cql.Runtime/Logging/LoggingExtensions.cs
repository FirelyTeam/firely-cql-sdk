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
                // The text is passed as an argument, never as the template: CQL authors write braces in messages.
                logger.Log(level, new EventId(default, args.Code), "{Message}", args.Message);
            };

            return ctx;
        }

        // Spec §9.B, Message: "If no severity is supplied, a default severity of Message is assumed." A severity
        // the specification does not name is logged like Message, so that a misspelt one is not dropped.
        private static LogLevel Level(MessageEventArgs args) =>
            args.Severity?.ToLowerInvariant() switch
            {
                "error" => LogLevel.Error,
                "warning" => LogLevel.Warning,
                "debug" => LogLevel.Debug,
                "trace" => LogLevel.Trace,
                _ => LogLevel.Information,
            };
    }
}