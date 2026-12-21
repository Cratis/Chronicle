// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Arc.Commands;
using Cratis.Chronicle.Setup;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Maps typed namespace failures before Arc converts them to unstructured exception messages.</summary>
public sealed class NamespaceCommandExceptionMapper : ICommandExceptionMapper
{
    /// <inheritdoc/>
    public bool TryMap(CommandContext context, Exception exception, [NotNullWhen(true)] out CommandResult? result)
    {
        var codes = NamespaceExceptionCodes.CodesFor(exception);
        KernelCommandExecution.ReportFailure(context, exception, codes);
        if (codes.Count == 0)
        {
            result = null;
            return false;
        }

        result = new CommandResult
        {
            CorrelationId = context.CorrelationId,
            ExceptionMessages = [.. codes],
            ExceptionStackTrace = string.Empty
        };
        return true;
    }
}
