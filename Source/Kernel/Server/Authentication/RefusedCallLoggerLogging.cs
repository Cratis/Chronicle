// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.Authentication;

internal static partial class RefusedCallLoggerLogging
{
    [LoggerMessage(LogLevel.Warning, "Refused {Rpc} as {Outcome}: {Reason} ({Detail}) from {SubjectFingerprint}; {Suppressed} refusals suppressed since the last entry")]
    internal static partial void CallRefused(this ILogger<RefusedCallLogger> logger, string rpc, string outcome, string reason, string detail, string subjectFingerprint, int suppressed);

    [LoggerMessage(LogLevel.Debug, "Could not work out why a call was refused ({ExceptionType})")]
    internal static partial void FailedToLogRefusal(this ILogger<RefusedCallLogger> logger, string exceptionType);
}
