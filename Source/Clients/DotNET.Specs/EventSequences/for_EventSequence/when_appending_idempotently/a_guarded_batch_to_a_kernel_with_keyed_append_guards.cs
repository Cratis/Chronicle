// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences.Concurrency;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_idempotently;

public class a_guarded_batch_to_a_kernel_with_keyed_append_guards : given.an_idempotent_append
{
    void Establish() => _additionalCapabilities = [KernelCapabilities.KeyedAppendGuards];

    async Task Because() => await _eventSequence.AppendMany(
        [new("written-source", "one") { IdempotencyKey = _key }],
        concurrencyScopes: new Dictionary<EventSourceId, ConcurrencyScope> { ["guarded-source"] = new(7UL, "guarded-source") });

    [Fact] void should_send_the_guard_for_the_unwritten_source() => _batchRequest.ConcurrencyScopes.ShouldContain(_ =>
        _.EventSourceId == "guarded-source" && _.Scope.EventSourceId && _.Scope.SequenceNumber == 7UL);
}
