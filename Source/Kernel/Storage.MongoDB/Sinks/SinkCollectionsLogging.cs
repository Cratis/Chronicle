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
}
