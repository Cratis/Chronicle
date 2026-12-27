// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ReadModels;

internal static partial class ReadModelsManagerLogging
{
    [LoggerMessage(LogLevel.Warning, "Read models '{ReadModel}' (container '{Container}') and '{Other}' (container '{OtherContainer}') in event store '{EventStore}' share replay collection '{Collection}'; a replay that touches the other read model's collections is refused by the MongoDB sink until one container is changed with UpdateDefinition")]
    internal static partial void ReplayCollisionAlreadyRegistered(
        this ILogger<ReadModelsManager> logger,
        string eventStore,
        ReadModelIdentifier readModel,
        ReadModelContainerName container,
        ReadModelIdentifier other,
        ReadModelContainerName otherContainer,
        string collection);

    [LoggerMessage(LogLevel.Warning, "Read model '{ReadModel}' in event store '{EventStore}' now keeps times of day as text, but a container written before still holds them without the digits below a millisecond. Replay the read model to convert it. The replay must write at least one document; until then the container keeps its format")]
    internal static partial void TimesOfDayAreKeptAsTextFromNowOn(this ILogger<ReadModelsManager> logger, string eventStore, ReadModelIdentifier readModel);

    [LoggerMessage(LogLevel.Warning, "Read model '{ReadModel}' in event store '{EventStore}' no longer keeps times of day as text, but a container written before still holds text. Replay the read model to convert it; its times of day then lose the digits below a millisecond. The replay must write at least one document; until then the container keeps its format")]
    internal static partial void TimesOfDayAreNoLongerKeptAsText(this ILogger<ReadModelsManager> logger, string eventStore, ReadModelIdentifier readModel);
}
