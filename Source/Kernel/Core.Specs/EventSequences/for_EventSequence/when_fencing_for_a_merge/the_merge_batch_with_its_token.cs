// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_fencing_for_a_merge;

public class the_merge_batch_with_its_token : given.an_idempotent_batch
{
    readonly Guid _token = Guid.NewGuid();

    async Task Establish() => await _eventSequence.FenceForMerge(_token, _events.Select(@event => @event.EventSourceId).ToArray());

    async Task Because() => _batchResult = await _eventSequence.AppendMergeBatch(_token, _events, _batchKeys, CorrelationId.New(), [], Identity.System, _batchScopes);

    [Fact] void should_append_the_merge_batch() => _batchResult.IsSuccess.ShouldBeTrue();
    [Fact] void should_store_all_the_events() => _written.Count.ShouldEqual(_events.Count);
}
