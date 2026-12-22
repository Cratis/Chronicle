// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server;

internal static partial class GlobalExceptionHandlerLogging
{
    [LoggerMessage(LogLevel.Error, "Unhandled exception while serving an HTTP request (trace id {TraceId})")]
    internal static partial void UnhandledException(this ILogger<GlobalExceptionHandler> logger, Exception exception, string traceId);

    [LoggerMessage(LogLevel.Debug, "Rejected an HTTP request with status {Status} (trace id {TraceId})")]
    internal static partial void RequestRejected(this ILogger<GlobalExceptionHandler> logger, Exception exception, int status, string traceId);
}
