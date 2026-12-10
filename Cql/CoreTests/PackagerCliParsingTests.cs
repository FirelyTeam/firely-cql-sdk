/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using Hl7.Cql.CodeGeneration.NET;
using Hl7.Cql.Packager;
using Hl7.Cql.Packager.Commands.CqlToFhir;
using Hl7.Cql.Packager.Commands.ElmToFhir;
using Hl7.Cql.Packager.Commands.ExtractLibraryAttachments;
using Hl7.Cql.Packager.Commands.Global;
using Hl7.Cql.Packager.Commands.Logging;
using Hl7.Cql.Packager.Commands.ReplaceLibraryAttachments;
using Microsoft.Extensions.Logging;
using System.CommandLine;

namespace CoreTests;

/// <summary>
/// Pins how the Packager CLI turns command-line arguments into its command records. An option that is not given
/// must bind as <see langword="null"/>, which the configuration mapping reads as "keep the configured value".
/// </summary>
[TestClass]
public class PackagerCliParsingTests
{
    private DirectoryInfo _tempDir = null!;

    [TestInitialize]
    public void CreateTempDir() =>
        _tempDir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "PackagerCliParsingTests", Guid.NewGuid().ToString("N")));

    [TestCleanup]
    public void DeleteTempDir() => _tempDir.Delete(recursive: true);

    private string Dir(string name) => Directory.CreateDirectory(Path.Combine(_tempDir.FullName, name)).FullName;

    private string File(string name)
    {
        var path = Path.Combine(_tempDir.FullName, name);
        System.IO.File.WriteAllText(path, "{}");
        return path;
    }

    private string MissingPath(string name) => Path.Combine(_tempDir.FullName, "missing", name);

    [TestMethod]
    public void Cql_OptionsNotGiven_BindAsNull()
    {
        var cql = Dir("cql");

        var result = Invoke<CqlToFhirCommand>(CqlToFhirCommand.Name, CqlToFhirCommand.Options, "cql", "--cql", cql);

        result.ExitCode.Should().Be(0);
        var c = result.Command!;
        c.Cql.FullName.Should().Be(cql);
        new object?[]
            {
                c.Elm, c.Cs, c.Dll, c.Pdb, c.Fhir, c.Libraries, c.Measures, c.OverrideUtcDateTime, c.CanonicalRootUrl,
                c.MeasureGroupCodeSystem, c.CsNamespace, c.JsonPretty, c.FlattenDirHierarchy, c.DebugSymbols,
            }
            .Should().AllSatisfy(v => v.Should().BeNull());
        result.Logging.Should().Be(new LoggingCommand(null, null, null, null));
        result.Global.Should().NotBeNull();
    }

    [TestMethod]
    public void Cql_EveryOption_BindsItsValue()
    {
        string cql = Dir("cql"), elm = Dir("elm"), cs = Dir("cs"), dll = Dir("dll"), pdb = Dir("pdb"),
            fhir = Dir("fhir"), libraries = Dir("libraries"), measures = Dir("measures");

        var result = Invoke<CqlToFhirCommand>(
            CqlToFhirCommand.Name, CqlToFhirCommand.Options,
            "cql",
            "--cql", cql, "--elm", elm, "--cs", cs, "--dll", dll, "--pdb", pdb,
            "--fhir", fhir, "--libraries", libraries, "--measures", measures,
            "--canonical-root-url", "https://example.org/fhir",
            "--measure-group-code-system", "https://example.org/codes",
            "--override-utc-date-time", "2026-01-02T03:04:05Z",
            "--json-pretty",
            "--debug-symbols", "PortablePdb",
            "--cs-namespace", "My.Namespace",
            "--flatten-dir-hierarchy");

        result.ExitCode.Should().Be(0);
        var c = result.Command!;
        c.Cql.FullName.Should().Be(cql);
        c.Elm!.FullName.Should().Be(elm);
        c.Cs!.FullName.Should().Be(cs);
        c.Dll!.FullName.Should().Be(dll);
        c.Pdb!.FullName.Should().Be(pdb);
        c.Fhir!.FullName.Should().Be(fhir);
        c.Libraries!.FullName.Should().Be(libraries);
        c.Measures!.FullName.Should().Be(measures);
        c.CanonicalRootUrl.Should().Be("https://example.org/fhir");
        c.MeasureGroupCodeSystem.Should().Be("https://example.org/codes");
        c.OverrideUtcDateTime.Should().Be(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
        c.JsonPretty.Should().BeTrue();
        c.DebugSymbols.Should().Be(DebugSymbolsFormat.PortablePdb);
        c.CsNamespace.Should().Be("My.Namespace");
        c.FlattenDirHierarchy.Should().BeTrue();
    }

    [TestMethod]
    public void Cql_BoolOptionWithExplicitFalse_BindsFalse()
    {
        var result = Invoke<CqlToFhirCommand>(
            CqlToFhirCommand.Name, CqlToFhirCommand.Options, "cql", "--cql", Dir("cql"), "--json-pretty", "false");

        result.ExitCode.Should().Be(0);
        result.Command!.JsonPretty.Should().BeFalse();
    }

    [TestMethod]
    public void Cql_RequiredOptionMissing_FailsWithoutRunning()
    {
        var result = Invoke<CqlToFhirCommand>(CqlToFhirCommand.Name, CqlToFhirCommand.Options, "cql", "--elm", Dir("elm"));

        result.ExitCode.Should().NotBe(0);
        result.Command.Should().BeNull();
    }

    [TestMethod]
    public void Cql_InputDirectoryMissing_FailsWithoutRunning()
    {
        var result = Invoke<CqlToFhirCommand>(CqlToFhirCommand.Name, CqlToFhirCommand.Options, "cql", "--cql", MissingPath("cql"));

        result.ExitCode.Should().NotBe(0);
        result.Command.Should().BeNull();
    }

    [TestMethod]
    public void Elm_OptionsNotGiven_BindAsNull()
    {
        var elm = Dir("elm");

        var result = Invoke<ElmToFhirCommand>(ElmToFhirCommand.Name, ElmToFhirCommand.Options, "elm", "--elm", elm);

        result.ExitCode.Should().Be(0);
        var c = result.Command!;
        c.Elm.FullName.Should().Be(elm);
        new object?[]
            {
                c.Cql, c.Cs, c.Dll, c.Pdb, c.Fhir, c.Libraries, c.Measures, c.OverrideUtcDateTime, c.CanonicalRootUrl,
                c.MeasureGroupCodeSystem, c.CsNamespace, c.JsonPretty, c.FlattenDirHierarchy, c.DebugSymbols,
            }
            .Should().AllSatisfy(v => v.Should().BeNull());
    }

    [TestMethod]
    public void Elm_InputOptions_BindTheirValues()
    {
        string cql = Dir("cql"), elm = Dir("elm"), fhir = Dir("fhir");

        var result = Invoke<ElmToFhirCommand>(
            ElmToFhirCommand.Name, ElmToFhirCommand.Options,
            "elm", "--elm", elm, "--cql", cql, "--fhir", fhir, "--debug-symbols", "Embedded", "--cs-namespace", "N");

        result.ExitCode.Should().Be(0);
        var c = result.Command!;
        c.Elm.FullName.Should().Be(elm);
        c.Cql!.FullName.Should().Be(cql);
        c.Fhir!.FullName.Should().Be(fhir);
        c.DebugSymbols.Should().Be(DebugSymbolsFormat.Embedded);
        c.CsNamespace.Should().Be("N");
    }

    [TestMethod]
    public void ExtractLibraryAttachments_EveryOption_BindsItsValue()
    {
        string library = File("Library-A.json"), cql = Dir("cql"), elm = Dir("elm"), cs = Dir("cs"), dll = Dir("dll"), pdb = Dir("pdb");

        var result = Invoke<ExtractLibraryAttachmentsCommand>(
            ExtractLibraryAttachmentsCommand.Name, ExtractLibraryAttachmentsCommand.Options,
            "extract-library-attachments",
            "--library-file", library, "--cql-dir", cql, "--elm-dir", elm, "--csharp-dir", cs, "--dll-dir", dll, "--pdb-dir", pdb);

        result.ExitCode.Should().Be(0);
        var c = result.Command!;
        c.LibraryFile.FullName.Should().Be(library);
        c.CqlDir!.FullName.Should().Be(cql);
        c.ElmDir!.FullName.Should().Be(elm);
        c.CSharpDir!.FullName.Should().Be(cs);
        c.DllDir!.FullName.Should().Be(dll);
        c.PdbDir!.FullName.Should().Be(pdb);
    }

    [TestMethod]
    public void ExtractLibraryAttachments_LibraryFileMissing_FailsWithoutRunning()
    {
        var result = Invoke<ExtractLibraryAttachmentsCommand>(
            ExtractLibraryAttachmentsCommand.Name, ExtractLibraryAttachmentsCommand.Options,
            "extract-library-attachments", "--library-file", MissingPath("Library-A.json"), "--cql-dir", Dir("cql"));

        result.ExitCode.Should().NotBe(0);
        result.Command.Should().BeNull();
    }

    [TestMethod]
    public void ReplaceLibraryAttachments_EveryOption_BindsItsValue()
    {
        string library = File("Library-A.json"), cql = File("A.cql"), elm = File("A.json"), cs = File("A.g.cs"),
            dll = File("A.dll"), pdb = File("A.pdb");
        var outFile = Path.Combine(_tempDir.FullName, "Library-A.out.json");

        var result = Invoke<ReplaceLibraryAttachmentsCommand>(
            ReplaceLibraryAttachmentsCommand.Name, ReplaceLibraryAttachmentsCommand.Options,
            "replace-library-attachments",
            "--library-file", library, "--library-out-file", outFile, "--cql-file", cql, "--elm-file", elm,
            "--csharp-file", cs, "--dll-file", dll, "--pdb-file", pdb, "--json-pretty");

        result.ExitCode.Should().Be(0);
        var c = result.Command!;
        c.LibraryFile.FullName.Should().Be(library);
        c.LibraryOutFile!.FullName.Should().Be(outFile);
        c.CqlFile!.FullName.Should().Be(cql);
        c.ElmFile!.FullName.Should().Be(elm);
        c.CSharpFile!.FullName.Should().Be(cs);
        c.DllFile!.FullName.Should().Be(dll);
        c.PdbFile!.FullName.Should().Be(pdb);
        c.JsonPretty.Should().BeTrue();
    }

    [TestMethod]
    public void ReplaceLibraryAttachments_OptionsNotGiven_BindAsNull()
    {
        var result = Invoke<ReplaceLibraryAttachmentsCommand>(
            ReplaceLibraryAttachmentsCommand.Name, ReplaceLibraryAttachmentsCommand.Options,
            "replace-library-attachments", "--library-file", File("Library-A.json"));

        result.ExitCode.Should().Be(0);
        var c = result.Command!;
        new object?[] { c.LibraryOutFile, c.CqlFile, c.ElmFile, c.CSharpFile, c.DllFile, c.PdbFile, c.JsonPretty }
            .Should().AllSatisfy(v => v.Should().BeNull());
    }

    [TestMethod]
    public void GlobalOptions_AfterTheCommand_BindTheirValues()
    {
        var logFile = Path.Combine(_tempDir.FullName, "packager.log");

        var result = Invoke<CqlToFhirCommand>(
            CqlToFhirCommand.Name, CqlToFhirCommand.Options,
            "cql", "--cql", Dir("cql"),
            "--log-append", "--console-log-level", "Debug", "--file-log-level", "Warning", "--log-file", logFile,
            "--profile", "MyProfile");

        result.ExitCode.Should().Be(0);
        var l = result.Logging!;
        l.LogAppend.Should().BeTrue();
        l.ConsoleLogLevel.Should().Be(LogLevel.Debug);
        l.FileLogLevel.Should().Be(LogLevel.Warning);
        l.LogFile!.FullName.Should().Be(logFile);
        result.Global!.Profile.Should().Be("MyProfile");
    }

    [TestMethod]
    public void GlobalOptions_BeforeTheCommand_BindTheirValues()
    {
        var result = Invoke<CqlToFhirCommand>(
            CqlToFhirCommand.Name, CqlToFhirCommand.Options,
            "--console-log-level", "Error", "--profile", "Other", "cql", "--cql", Dir("cql"));

        result.ExitCode.Should().Be(0);
        result.Logging!.ConsoleLogLevel.Should().Be(LogLevel.Error);
        result.Global!.Profile.Should().Be("Other");
    }

    private static readonly Dictionary<Type, Func<ParseResult, object>> Binders = new()
    {
        [typeof(CqlToFhirCommand)] = CqlToFhirCommand.Bind,
        [typeof(ElmToFhirCommand)] = ElmToFhirCommand.Bind,
        [typeof(ExtractLibraryAttachmentsCommand)] = ExtractLibraryAttachmentsCommand.Bind,
        [typeof(ReplaceLibraryAttachmentsCommand)] = ReplaceLibraryAttachmentsCommand.Bind,
    };

    private sealed record InvokeResult<TCommand>(int ExitCode, LoggingCommand? Logging, GlobalCommand? Global, TCommand? Command);

    /// <summary>
    /// Builds a root command the way <see cref="Program"/> does, with one subcommand whose handler captures what was bound.
    /// </summary>
    private static InvokeResult<TCommand> Invoke<TCommand>(string name, Option[] options, params string[] args)
        where TCommand : class
    {
        LoggingCommand? logging = null;
        GlobalCommand? global = null;
        TCommand? command = null;

        var root = new RootCommand()
            .AddGlobalOptions(LoggingCommand.Options)
            .AddGlobalOptions(GlobalCommand.Options);
        root.Subcommands.Add(
            new Command(name)
                .AddOptions(options)
                .SetHandler(parseResult =>
                {
                    logging = LoggingCommand.Bind(parseResult);
                    global = GlobalCommand.Bind(parseResult);
                    command = (TCommand)Binders[typeof(TCommand)](parseResult);
                    return 0;
                }));

        var exitCode = root.Parse(args).Invoke(new InvocationConfiguration { Output = TextWriter.Null, Error = TextWriter.Null });
        return new(exitCode, logging, global, command);
    }
}
