// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Servers;

/// <summary>
/// Holds log messages for <see cref="ServerInstancesQuery"/>.
/// </summary>
internal static partial class ServerInstancesQueryLogMessages
{
    [LoggerMessage(LogLevel.Warning, "Could not poll the server instances in the cluster. Observers keep the last known snapshot until the next poll.")]
    internal static partial void FailedToPollServerInstances(this ILogger<ServerInstancesQuery> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Server instance '{Silo}' did not return its metrics. It is left out of the snapshot until it answers.")]
    internal static partial void FailedToGetServerInstanceMetrics(this ILogger<ServerInstancesQuery> logger, SiloAddress silo, Exception exception);
}
