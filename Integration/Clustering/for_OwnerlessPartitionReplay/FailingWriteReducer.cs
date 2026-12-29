// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Reducers;

namespace Cratis.Chronicle.Integration.Clustering.for_OwnerlessPartitionReplay;

public class FailingWriteReducer : IReducerFor<FailingWriteReadModel>
{
    public Task<FailingWriteReadModel?> OnOwnerlessEvent(OwnerlessEvent @event, FailingWriteReadModel? current, EventContext eventContext) =>
        Task.FromResult<FailingWriteReadModel?>(new((current?.Count ?? 0) + 1));
}
