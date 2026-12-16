// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Execution;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_an_idempotency_key;

public class and_a_forwarded_batch_arrives_without_the_forward_flag : given.an_event_sequence_with_idempotency_keys
{
    string _batchIdentity = null!;
    string _singleIdentity = null!;

    async Task Because()
    {
        // The Orleans concept serializer sends only the key value, so the flag never survives the grain call.
        await _eventSequence.AppendForwardedBatchFromSubscription([_request], [new IdempotencyKey("one")], CorrelationId.New(), [], Concepts.Identities.Identity.System);
        _batchIdentity = _written.Last().Identity!.Id;
        _written.Clear();
        await _eventSequence.AppendForwardedFromSubscription(_request, _key, CorrelationId.New(), [], Concepts.Identities.Identity.System, _scope);
        _singleIdentity = _written.Last().Identity!.Id;
    }

    [Fact] void should_store_the_batch_identity_in_the_forward_domain() => _batchIdentity.ShouldEqual("kernel-forward:one");
    [Fact] void should_use_the_same_identity_as_a_single_forward() => _batchIdentity.ShouldEqual(_singleIdentity);
}
