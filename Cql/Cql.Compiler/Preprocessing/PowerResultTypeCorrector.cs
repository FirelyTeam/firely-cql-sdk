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
/// Makes a <see cref="Power"/> over Integer or Long operands a Decimal power where its result can be a fraction or
/// is declared as a Decimal: its operands are converted to Decimal and its result type is Decimal.
/// <list type="bullet">
/// <item>The exponent is a negative constant. ELM that follows the CQL specification declares the result as Integer
/// or Long, which cannot hold a fraction.</item>
/// <item>The result is declared as Decimal, as ELM of this SDK's translator declares it for an exponent that is not
/// a constant of zero or more.</item>
/// </list>
/// Every other power keeps the Integer or Long result that the ELM declares.
/// </summary>
internal class PowerResultTypeCorrector(ILogger<PowerResultTypeCorrector> logger)
{
    private readonly ElmTreeWalker _walker = ElmTreeWalker.Create((self, node) =>
    {
        if (node is Power { operand: [var argument, var exponent] } power
            && WholeNumberPower.IsWholeNumber(argument)
            && WholeNumberPower.IsWholeNumber(exponent)
            && (WholeNumberPower.IsTyped(power, SystemTypes.DecimalType) || WholeNumberPower.ConstantSign(exponent) == -1))
        {
            logger.LogDebug(
                "Correcting Power result type from '{fromType}' to '{toType}' @ {locator}.\n{expressionKey}",
                power.resultTypeName,
                SystemTypes.DecimalType,
                power.locator,
                logger.IsEnabled(LogLevel.Debug) ? self.ContextStackString : "");
            WholeNumberPower.ToDecimalPower(power);
        }

        return false;
    });

    public void Fix(Library library)
    {
        logger.LogDebug("Preprocessing library '{library}'", library.VersionedLibraryIdentifier);
        _walker.Start(library);
    }

}
