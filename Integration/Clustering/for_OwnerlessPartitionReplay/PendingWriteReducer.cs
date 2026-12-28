// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Reducers;

namespace Cratis.Chronicle.Integration.Clustering.for_OwnerlessPartitionReplay;

public class PendingWriteReducer : IReducerFor<PendingWriteReadModel>
{
    public Task<PendingWriteReadModel?> OnOwnerlessEvent(OwnerlessEvent @event, PendingWriteReadModel? current, EventContext eventContext)
    {
        OwnerlessDeliveries.All.Enqueue((eventContext.EventSourceId, @event.Sequence));
        return Task.FromResult<PendingWriteReadModel?>(new((current?.Count ?? 0) + 1));
    }
}
