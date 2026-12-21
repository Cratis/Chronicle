// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Holds log messages for <see cref="BranchStorageRemover"/>.
/// </summary>
internal static partial class BranchStorageRemoverLogging
{
    [LoggerMessage(LogLevel.Warning, "Could not remove the events and observers of ended '{Scope}'; they are left unreachable")]
    internal static partial void FailedRemovingEvents(this ILogger<BranchStorageRemover> logger, Exception exception, string scope);

    [LoggerMessage(LogLevel.Warning, "Could not remove read model '{Container}' of ended '{Scope}'; it is left unreachable")]
    internal static partial void FailedRemovingReadModel(this ILogger<BranchStorageRemover> logger, Exception exception, string container, string scope);

    [LoggerMessage(LogLevel.Warning, "Could not finish removing storage of ended '{Scope}'")]
    internal static partial void FailedFinishingStorageRemoval(this ILogger<BranchStorageRemover> logger, Exception exception, string scope);

    [LoggerMessage(LogLevel.Warning, "Could not remove storage of ended '{Scope}'; the removal will be retried")]
    internal static partial void FailedRemovingStorage(this ILogger<BranchStorageCleanup> logger, Exception exception, string scope);

    [LoggerMessage(LogLevel.Debug, "Skipping storage removal for '{Scope}'; no removal is pending")]
    internal static partial void SkippingStorageRemoval(this ILogger<BranchStorageCleanup> logger, string scope);
}
