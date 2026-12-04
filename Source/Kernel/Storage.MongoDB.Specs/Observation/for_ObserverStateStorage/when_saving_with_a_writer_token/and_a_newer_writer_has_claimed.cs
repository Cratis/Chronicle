// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Observation;

using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateStorage.when_saving_with_a_writer_token;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_a_newer_writer_has_claimed(ReplicaSetMongoDBFixture fixture) : given.a_real_observer_state_storage(fixture)
{
    static readonly ObserverId _observerId = "fenced";

    ObserverWriterToken _first;
    ObserverWriterToken _second;
    Exception _error;
    KernelObserverState _stored;

    async Task Establish()
    {
        await _storage.Save(new() { Identifier = _observerId }, EventSequenceId.Log);
        _first = await _storage.ClaimWriter(_observerId, EventSequenceId.Log);
        _second = await _storage.ClaimWriter(_observerId, EventSequenceId.Log);
        await _storage.Save(new() { Identifier = _observerId, NextEventSequenceNumber = 120UL }, EventSequenceId.Log, _second);
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => _storage.Save(new() { Identifier = _observerId, NextEventSequenceNumber = 100UL }, EventSequenceId.Log, _first));
        _stored = await _storage.Get(_observerId);
    }

    [Fact] void should_refuse_the_stale_writer() => _error.ShouldBeOfExactType<StaleObserverStateWriter>();
    [Fact] void should_keep_the_newer_checkpoint() => _stored.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)120UL);
}
