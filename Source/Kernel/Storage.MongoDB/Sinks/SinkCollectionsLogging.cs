// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

internal static partial class SinkCollectionsLogging
{
    [LoggerMessage(LogLevel.Error, "A destructive {Operation} of collection '{Collection}' for read model '{ReadModel}' was refused")]
    internal static partial void SinkCollectionOperationRefused(this ILogger<SinkCollections> logger, SinkCollectionOperation operation, string collection, ReadModelIdentifier readModel, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Collection '{Collection}' of read model '{ReadModel}' holds times of day as dates although text is requested. A replay that writes at least one document is needed to store them as text")]
    internal static partial void ContainerHoldsTimesOfDayAsDates(this ILogger<SinkCollections> logger, string collection, ReadModelIdentifier readModel);
}
