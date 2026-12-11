/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Packager.Options;

namespace Hl7.Cql.Packager.Commands.ExtractLibraryAttachments;

[UsedImplicitly]
internal record ExtractLibraryAttachmentsCommand
(
    // Do not rename these properties, they must match the command line options
    FileInfo LibraryFile,
    DirectoryInfo? CqlDir,
    DirectoryInfo? ElmDir,
    DirectoryInfo? CSharpDir,
    DirectoryInfo? DllDir,
    DirectoryInfo? PdbDir)
{
    public const string Name = "extract-library-attachments";

    public static readonly string Description =
        "ALPHA FEATURE: This command is currently in alpha and its behavior may change in future releases." +
        NewLine + NewLine +
        "Extract attachments from a FHIR Library resource to individual files. " +
        "Given a FHIR Library resource file, this command extracts embedded attachments " +
        "(CQL, ELM, C#, DLL, PDB) and saves them to the specified output directories." +
        NewLine + NewLine + NewLine +
        "Exit Codes:" + NewLine +
        "  " + ExitCodes.Success.CodeWithMessage + NewLine +
        "  " + ExitCodes.NoOutputDirs.CodeWithMessage + NewLine +
        "  " + ExitCodes.LibraryExtractionError.CodeWithMessage + NewLine +
        "  " + ExitCodes.LibraryMissingName.CodeWithMessage + NewLine +
        "  " + ExitCodes.LogFileSetupError.CodeWithMessage;

    private static readonly Option<FileInfo> LibraryFileOption =
        Option<FileInfo>(
                "--library-file",
                """
                FHIR Library resource file in JSON format containing embedded attachments.
                """)
            .IsRequired()
            .AcceptExistingOnly();

    private static readonly Option<DirectoryInfo> CqlDirOption =
        Option<DirectoryInfo>(
            "--cql-dir",
            """
            CQL output directory for extracted CQL files "*.cql".
            (At least one output directory must be specified)
            """);

    private static readonly Option<DirectoryInfo> ElmDirOption =
        Option<DirectoryInfo>(
            "--elm-dir",
            """
            ELM output directory for extracted ELM JSON files "*.json".
            (At least one output directory must be specified)
            """);

    private static readonly Option<DirectoryInfo> CsharpDirOption =
        Option<DirectoryInfo>(
            "--csharp-dir",
            """
            C# output directory for extracted C# source code files "*.g.cs".
            (At least one output directory must be specified)
            """);

    private static readonly Option<DirectoryInfo> DllDirOption =
        Option<DirectoryInfo>(
            "--dll-dir",
            """
            DLL output directory for extracted .NET assembly libraries "*.dll".
            (At least one output directory must be specified)
            """);

    private static readonly Option<DirectoryInfo> PdbDirOption =
        Option<DirectoryInfo>(
            "--pdb-dir",
            """
            PDB output directory for extracted portable debug symbol files "*.pdb".
            (At least one output directory must be specified)
            """);

    public static readonly Option[] Options =
    [
        LibraryFileOption,
        CqlDirOption,
        ElmDirOption,
        CsharpDirOption,
        DllDirOption,
        PdbDirOption,
    ];

    public static ExtractLibraryAttachmentsCommand Bind(ParseResult parseResult) =>
        new(
            LibraryFile: parseResult.GetValue(LibraryFileOption)!,
            CqlDir: parseResult.GetValue(CqlDirOption),
            ElmDir: parseResult.GetValue(ElmDirOption),
            CSharpDir: parseResult.GetValue(CsharpDirOption),
            DllDir: parseResult.GetValue(DllDirOption),
            PdbDir: parseResult.GetValue(PdbDirOption));

    public static Command CreateCommand() =>
        new Command(Name, Description)
            .AddOptions(Options)
            .SetHandler(ExtractLibraryAttachmentsProgram.CommandHandler);

    public IEnumerable<(object? value, string[] sectionPath)> GetConfigMapping() =>
    [
        (LibraryFile, [ExtractLibraryAttachmentsOptions.ConfigSection, nameof(ExtractLibraryAttachmentsOptions.LibraryFile)]),
        (CqlDir, [ExtractLibraryAttachmentsOptions.ConfigSection, nameof(ExtractLibraryAttachmentsOptions.CqlOutDir)]),
        (ElmDir, [ExtractLibraryAttachmentsOptions.ConfigSection, nameof(ExtractLibraryAttachmentsOptions.ElmOutDir)]),
        (CSharpDir, [ExtractLibraryAttachmentsOptions.ConfigSection, nameof(ExtractLibraryAttachmentsOptions.CSharpOutDir)]),
        (DllDir, [ExtractLibraryAttachmentsOptions.ConfigSection, nameof(ExtractLibraryAttachmentsOptions.DllOutDir)]),
        (PdbDir, [ExtractLibraryAttachmentsOptions.ConfigSection, nameof(ExtractLibraryAttachmentsOptions.PdbOutDir)])
    ];
}
