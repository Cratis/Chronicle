// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences.Concurrency;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_idempotently;

public class a_batch_without_an_active_guard_on_another_source : given.an_idempotent_append
{
    async Task Because() => await _eventSequence.AppendMany(
        [new("written-source", "one") { IdempotencyKey = _key }],
        concurrencyScopes: new Dictionary<EventSourceId, ConcurrencyScope>
        {
            ["written-source"] = new(7UL, "written-source"),
            ["unset-source"] = ConcurrencyScope.NotSet,
            ["unavailable-source"] = new(EventSequenceNumber.Unavailable)
        });

    [Fact] void should_send_the_keyed_batch_with_its_written_source_guard() => _batchRequest.ConcurrencyScopes.ShouldContain(_ =>
        _.EventSourceId == "written-source" && _.Scope.SequenceNumber == 7UL);
}
