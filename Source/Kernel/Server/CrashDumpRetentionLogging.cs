// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server;

internal static partial class CrashDumpRetentionLogging
{
    [LoggerMessage(LogLevel.Warning, "Crash dump retention skipped: DOTNET_DbgMiniDumpName is not a supported retention pattern")]
    internal static partial void CrashDumpPatternNotSupported(this ILogger logger);

    [LoggerMessage(LogLevel.Warning, "Crash dump retention skipped deletion: the directory has more than {Limit} entries")]
    internal static partial void CrashDumpEntryLimitExceeded(this ILogger logger, int limit);

    [LoggerMessage(LogLevel.Warning, "Crash dump retention exceeded its {Budget} time budget; startup will continue without waiting for outstanding disk operations")]
    internal static partial void CrashDumpRetentionTimedOut(this ILogger logger, TimeSpan budget);

    [LoggerMessage(LogLevel.Warning, "Crash dump retention did not finish")]
    internal static partial void CrashDumpRetentionFailed(this ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Information, "Crash dump retention kept [{Kept}] and deleted [{Deleted}]")]
    internal static partial void CrashDumpRetentionCompleted(this ILogger logger, string kept, string deleted);
}
