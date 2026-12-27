// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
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

    [LoggerMessage(LogLevel.Warning, "Server '{Server}' has not answered that read model '{ReadModel}' in event store '{EventStore}' changed, and may still use its former definition. It is told again until it answers or leaves the cluster; a replay into a changed sink starts after that")]
    internal static partial void ServerDidNotAnswerChangedReadModel(this ILogger<ReadModelsManager> logger, string server, EventStoreName eventStore, ReadModelIdentifier readModel, Exception exception);

    [LoggerMessage(LogLevel.Warning, "The servers could not be told that read model '{ReadModel}' in event store '{EventStore}' changed, and may still use its former definition. This is tried again until it succeeds; a replay into a changed sink starts after that")]
    internal static partial void ChangedReadModelNotAnnounced(this ILogger<ReadModelsManager> logger, EventStoreName eventStore, ReadModelIdentifier readModel, Exception exception);
}
