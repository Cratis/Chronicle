// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Reducers;

namespace Cratis.Chronicle.Integration.for_EventSequence.given;

[DependencyInjection.IgnoreConvention]
public class ReducedContentMutationReducer : IReducerFor<ReducedContentMutationDocument>
{
    public Task<ReducedContentMutationDocument?> Recorded(ContentContributionRecorded @event, ReducedContentMutationDocument? current, EventContext context) =>
        Task.FromResult<ReducedContentMutationDocument?>(new(context.EventSourceId.Value, (current?.Total ?? 0) + @event.Amount));
}
