// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.MongoDB;

internal static partial class MongoDBCommandTelemetryLogging
{
    [LoggerMessage(LogLevel.Warning, "MongoDB {Command} on {CollectionClass} in database {Database} took {DurationMs} ms ({Outcome}), issued by grain type {GrainType}; {Suppressed} slow commands of this kind were not logged in the previous window")]
    internal static partial void SlowCommandCompleted(
        this ILogger logger,
        string command,
        string collectionClass,
        string database,
        double durationMs,
        string outcome,
        string grainType,
        int suppressed);

    [LoggerMessage(LogLevel.Warning, "MongoDB {Command} on {CollectionClass} in database {Database} has run for {AgeMs} ms without completing, issued by grain type {GrainType}; {OverThreshold} tracked commands are over the slow-command threshold")]
    internal static partial void SlowCommandInFlight(
        this ILogger logger,
        string command,
        string collectionClass,
        string database,
        double ageMs,
        string grainType,
        int overThreshold);
}
