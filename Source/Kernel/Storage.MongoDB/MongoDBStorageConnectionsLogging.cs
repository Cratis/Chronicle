// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.MongoDB;

internal static partial class MongoDBStorageConnectionsLogging
{
    [LoggerMessage(LogLevel.Warning, "Operations admitted before the removal of MongoDB database '{Name}' did not finish within {Timeout}; {Pending} still pending. The database was not dropped")]
    internal static partial void RemovalDrainTimedOut(this ILogger logger, string name, TimeSpan timeout, int pending);

    [LoggerMessage(LogLevel.Warning, "Dropping MongoDB database '{Name}' failed after the drop may have reached the server. Its handles stay closed until a retry drops it")]
    internal static partial void RemovalDropOutcomeUnknown(this ILogger logger, string name, Exception error);
}
