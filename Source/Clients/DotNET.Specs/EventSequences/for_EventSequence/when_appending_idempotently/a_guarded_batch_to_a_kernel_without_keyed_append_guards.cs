// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences.Concurrency;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_idempotently;

public class a_guarded_batch_to_a_kernel_without_keyed_append_guards : given.an_idempotent_append
{
    Exception _error;

    void Establish() => ((IKernelServerVersion)_connection).ServerVersion.Returns(new Version(19, 250, 0));

    async Task Because() => _error = await Catch.Exception(() => _eventSequence.AppendMany(
        [new("written-source", "one") { IdempotencyKey = _key }],
        concurrencyScopes: new Dictionary<EventSourceId, ConcurrencyScope> { ["guarded-source"] = new(7UL, "guarded-source") }));

    [Fact] void should_refuse() => _error.ShouldBeOfExactType<KeyedAppendGuardsNotSupported>();
    [Fact] void should_not_send_the_keyed_batch() => _batchRequest.ShouldBeNull();
    [Fact] void should_not_send_an_unkeyed_batch() => _sequences.DidNotReceive().AppendManyForEventSources(Arg.Any<Contracts.Sequences.AppendManyForEventSourcesRequest>(), Arg.Any<CallContext>());
}
