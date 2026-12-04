// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;

using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateStorage.when_saving_with_a_writer_token;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_the_writer_rewinds_the_position(ReplicaSetMongoDBFixture fixture) : given.a_real_observer_state_storage(fixture)
{
    static readonly ObserverId _observerId = "fenced";

    KernelObserverState _stored;

    async Task Establish()
    {
        await _storage.Save(new() { Identifier = _observerId }, EventSequenceId.Log);
        var writer = await _storage.ClaimWriter(_observerId, EventSequenceId.Log);
        await _storage.Save(new() { Identifier = _observerId, NextEventSequenceNumber = 120UL }, EventSequenceId.Log, writer);
        await _storage.Save(new() { Identifier = _observerId, NextEventSequenceNumber = 100UL }, EventSequenceId.Log, writer);
    }

    async Task Because() => _stored = await _storage.Get(_observerId);

    [Fact] void should_persist_the_lower_position() => _stored.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)100UL);
}
