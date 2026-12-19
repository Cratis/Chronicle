// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Holds log messages for <see cref="BranchMerger"/>.
/// </summary>
internal static partial class BranchMergerLogging
{
    [LoggerMessage(LogLevel.Warning, "Merged '{Scope}', but removing its storage failed and will be retried")]
    internal static partial void MergedButStorageRemovalFailed(this ILogger<BranchMerger> logger, Exception exception, string scope);

    [LoggerMessage(LogLevel.Warning, "Could not release the merge fence for '{Scope}'; the fence will expire on its own")]
    internal static partial void FailedReleasingMergeFence(this ILogger<BranchMerger> logger, Exception exception, string scope);

    [LoggerMessage(LogLevel.Warning, "Could not release the origin merge fence for '{Scope}' in '{EventSequenceId}'; the fence will expire on its own")]
    internal static partial void FailedReleasingOriginMergeFence(this ILogger<BranchMerger> logger, Exception exception, string scope, string eventSequenceId);
}
