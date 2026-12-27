// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

internal static partial class SinkCollectionsLogging
{
    [LoggerMessage(LogLevel.Error, "A destructive {Operation} of collection '{Collection}' for read model '{ReadModel}' was refused")]
    internal static partial void SinkCollectionOperationRefused(this ILogger<SinkCollections> logger, SinkCollectionOperation operation, string collection, ReadModelIdentifier readModel, Exception exception);

    [LoggerMessage(LogLevel.Error, "Could not rename '{Revert}' back to '{Collection}' for read model '{ReadModel}' after its replay could not be promoted")]
    internal static partial void CouldNotPutReadModelBack(this ILogger<SinkCollections> logger, string revert, string collection, ReadModelIdentifier readModel, Exception exception);

    [LoggerMessage(LogLevel.Error, "Could not rename '{Promoting}' to '{Collection}' for read model '{ReadModel}' to finish an earlier promotion before a new replay")]
    internal static partial void CouldNotFinishEarlierPromotion(this ILogger<SinkCollections> logger, string promoting, string collection, ReadModelIdentifier readModel, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Collection '{Collection}' of read model '{ReadModel}' holds times of day as dates although text is requested. A replay that writes at least one document is needed to store them as text")]
    internal static partial void ContainerHoldsTimesOfDayAsDates(this ILogger<SinkCollections> logger, string collection, ReadModelIdentifier readModel);

    [LoggerMessage(LogLevel.Information, "A replay of read model '{ReadModel}' was cut short while its result was being published. The rebuilt collection is now in place as '{Collection}'")]
    internal static partial void InterruptedPromotionFinished(this ILogger<SinkCollections> logger, ReadModelIdentifier readModel, string collection);

    [LoggerMessage(LogLevel.Warning, "The rebuilt collection of read model '{ReadModel}' is gone. The collection from before the replay, '{PreviousCollection}', is put back as '{Collection}'")]
    internal static partial void PreviousCollectionPutBack(this ILogger<SinkCollections> logger, ReadModelIdentifier readModel, string collection, string previousCollection);
}
