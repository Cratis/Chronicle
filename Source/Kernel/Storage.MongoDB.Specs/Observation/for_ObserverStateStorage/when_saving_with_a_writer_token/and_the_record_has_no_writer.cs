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
public class and_the_record_has_no_writer(ReplicaSetMongoDBFixture fixture) : given.a_real_observer_state_storage(fixture)
{
    static readonly ObserverId _observerId = "fenced";

    ObserverWriterToken _claimed;
    bool _accepted;
    KernelObserverState _stored;

    async Task Establish() => await _storage.Save(new() { Identifier = _observerId }, EventSequenceId.Log);

    async Task Because()
    {
        _claimed = await _storage.ClaimWriter(_observerId, EventSequenceId.Log);
        _accepted = await _storage.Save(new() { Identifier = _observerId, NextEventSequenceNumber = 7UL }, EventSequenceId.Log, _claimed);
        _stored = await _storage.Get(_observerId);
    }

    [Fact] void should_return_a_writer() => _claimed.ShouldNotEqual(ObserverWriterToken.None);
    [Fact] void should_accept_the_save_under_the_writer() => _accepted.ShouldBeTrue();
    [Fact] void should_persist_the_save() => _stored.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)7UL);
}
