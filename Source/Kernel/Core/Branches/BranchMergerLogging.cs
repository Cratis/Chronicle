// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.ReadModels;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Holds log messages for <see cref="BranchMerger"/>.
/// </summary>
internal static partial class BranchMergerLogging
{
    [LoggerMessage(LogLevel.Warning, "Could not remove the events and observers of merged '{Scope}'; they are left unreachable")]
    internal static partial void FailedRemovingEvents(this ILogger<BranchMerger> logger, Exception exception, BranchScope scope);

    [LoggerMessage(LogLevel.Warning, "Could not remove read model '{Container}' of merged '{Scope}'; it is left unreachable")]
    internal static partial void FailedRemovingReadModel(this ILogger<BranchMerger> logger, Exception exception, ReadModelContainerName container, BranchScope scope);
}
