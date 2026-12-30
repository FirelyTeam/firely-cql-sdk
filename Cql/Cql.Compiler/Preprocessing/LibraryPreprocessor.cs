/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;

namespace Hl7.Cql.Compiler.Preprocessing;

/// <summary>
/// Pre-processes the ELM library to correct some well-known bugs or omissions in the ELM produced by
/// the Java cql2elm tool.
/// </summary>
internal class LibraryPreprocessor(
    LibraryDefinitionCache definitions,
    ILoggerFactory loggerFactory)
{
    private readonly DuplicateOverloadCorrector _duplicateOverloadCorrector = new(loggerFactory.CreateLogger<DuplicateOverloadCorrector>());
    private readonly ExpressionRefCorrector _expressionRefCorrector = new(loggerFactory.CreateLogger<ExpressionRefCorrector>(), definitions);
    private readonly MissingResultTypeSpecifierCorrector _missingResultTypeSpecifierCorrector = new(loggerFactory.CreateLogger<MissingResultTypeSpecifierCorrector>());
    private readonly PowerResultTypeCorrector _powerResultTypeCorrector = new(loggerFactory.CreateLogger<PowerResultTypeCorrector>());
    private readonly ProfiledValueSetPropertyCorrector _profiledValueSetPropertyCorrector = new(loggerFactory.CreateLogger<ProfiledValueSetPropertyCorrector>());

    public void PreprocessLibrary(Library library)
    {
        _duplicateOverloadCorrector.Fix(library);
        _expressionRefCorrector.Fix(library);
        _missingResultTypeSpecifierCorrector.Fix(library);
        _powerResultTypeCorrector.Fix(library);
        _profiledValueSetPropertyCorrector.Fix(library);
    }
}