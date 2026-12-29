// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// The log messages of <see cref="FederationDialStatusSource"/>.
/// </summary>
internal static partial class FederationDialStatusSourceLogging
{
    [LoggerMessage(LogLevel.Warning, "The consumer that keeps the dialer session could not be asked for its state ({ExceptionType}); this silo's own record is used")]
    internal static partial void ConsumerNotAsked(this ILogger<FederationDialStatusSource> logger, string exceptionType);
}
