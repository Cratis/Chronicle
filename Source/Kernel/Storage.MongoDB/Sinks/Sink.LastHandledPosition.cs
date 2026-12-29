// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <content>
/// The position of the last event an instance has handled.
/// </content>
public partial class Sink
{
    /// <inheritdoc/>
    /// <exception cref="BulkWindowHasFailedWrites">A write held back in the live bulk window failed, so no position can be trusted.</exception>
    /// <exception cref="ReadModelPrimaryIsChanging">Promotion prevents a reliable answer; the caller can retry.</exception>
    public async Task<LastHandledPosition> GetLastHandledPosition(Key key)
    {
        var timeMode = await CapturePrimaryMode();

        // Only a stored position counts, so the writes held back are settled first. Their outcomes stay
        // unclaimed for the observer that owns them.
        var drained = await DrainBulk();
        EvictDrainedCache(drained.Batches);
        lock (_bulkLock)
        {
            if (_bulkWindowHasFailedWrites && !_bulkWindowIsReplay)
            {
                throw new BulkWindowHasFailedWrites();
            }
        }

        return await WithPrimaryRetry(async () =>
        {
            var documents = await ReadPrimary(FilterForKey(key, timeMode), 0);
            var instance = documents.SingleOrDefault();
            return instance is null ? LastHandledPosition.NoRow : PositionOf(instance);
        });
    }

    static LastHandledPosition PositionOf(BsonDocument instance) =>
        instance.TryGetValue(WellKnownProperties.LastHandledEventSequenceNumber, out var position) && position.IsNumeric
            ? LastHandledPosition.At((ulong)position.ToInt64())
            : LastHandledPosition.Unknown;
}
