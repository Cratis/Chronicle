// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Observation;

using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateStorage.when_saving_with_a_writer_token;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_the_record_was_deleted(ReplicaSetMongoDBFixture fixture) : given.a_real_observer_state_storage(fixture)
{
    static readonly ObserverId _observerId = "fenced";

    ObserverWriterToken _writer;
    Exception _error;
    KernelObserverState _stored;

    async Task Establish()
    {
        await _storage.Save(new() { Identifier = _observerId }, EventSequenceId.Log);
        _writer = await _storage.ClaimWriter(_observerId, EventSequenceId.Log);
        await _storage.Delete(_observerId);
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => _storage.Save(new() { Identifier = _observerId }, EventSequenceId.Log, _writer));
        _stored = await _storage.Get(_observerId);
    }

    [Fact] void should_refuse_the_stale_writer() => _error.ShouldBeOfExactType<StaleObserverStateWriter>();
    [Fact] void should_not_recreate_the_record() => _stored.Identifier.ShouldEqual(ObserverId.Unspecified);
}
