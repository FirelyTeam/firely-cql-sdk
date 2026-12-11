/*
 * Copyright(c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.Packager;

internal static class Extensions
{
    public static int RunProgram<TProgram>(this IHostBuilder hostBuilder)
        where TProgram : class, IProgram
    {
        hostBuilder.ConfigureServices((_, services) => services.AddScoped<IProgram, TProgram>());
        using var host = hostBuilder.Build();
        var rootServices = host.Services;

        var dumper = rootServices.GetRequiredService<OptionsConsoleDumper>();
        dumper.DumpToConsole();

        var hostApplicationLifetime = rootServices.GetRequiredService<IHostApplicationLifetime>();
        try
        {
            using IServiceScope scope = rootServices.CreateScope();
            var scopedServices = scope.ServiceProvider;
            var packagerCliProgram = scopedServices.GetRequiredService<IProgram>();
            var result = packagerCliProgram.Run();
            return result;
        }
        catch (Exception e)
        {
            var console = rootServices.GetService<PackagerConsole>();
            var logger = rootServices.GetService<ILogger<Program>>();
            logger?.LogError(e, "An error occurred while running PackagerCLI.");
            console?.Error.WriteLine("An error occurred while running PackagerCLI. Consult the build.log file for more detail.");
            return -1;
        }
        finally
        {
            var hostLifetime = hostApplicationLifetime;
            hostLifetime.StopApplication();
        }
    }

    public static Option<T> IsRequired<T>(this Option<T> option)
    {
        option.Required = true;
        return option;
    }

    public static TCommand AddOptions<TCommand>(
        this TCommand command,
        params Option[] options)
        where TCommand : Command
    {
        foreach (var option in options)
            command.Options.Add(option);
        return command;
    }

    public static TCommand AddGlobalOptions<TCommand>(
        this TCommand command,
        params Option[] options)
        where TCommand : Command
    {
        foreach (var option in options)
        {
            option.Recursive = true;
            command.Options.Add(option);
        }
        return command;
    }

    public static TCommand SetHandler<TCommand>(
        this TCommand command,
        Func<ParseResult, int> handler)
        where TCommand : Command
    {
        command.SetAction(handler);
        return command;
    }

    /// <summary>
    /// The value of <paramref name="option"/>, or <see langword="null"/> when the command line does not give it.
    /// A <see langword="null"/> leaves the configured value in place. A value the option takes by default, such as
    /// <see langword="false"/> for a <see cref="bool"/> option, is not given.
    /// </summary>
    public static T? GetValueIfGiven<T>(this ParseResult parseResult, Option<T> option)
        where T : struct =>
        parseResult.GetResult(option) is { Implicit: false } ? parseResult.GetValue(option) : null;
}
