// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateStorage.when_saving_with_a_writer_token;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_another_owner_holds_the_identifier(ReplicaSetMongoDBFixture fixture) : given.a_real_observer_state_storage(fixture)
{
    static readonly ObserverId _observerId = "fenced";

    ObserverWriterToken _claimed;
    bool _accepted;

    async Task Establish() => await _storage.Save(new() { Identifier = _observerId }, EventSequenceId.Inbox);

    async Task Because()
    {
        _claimed = await _storage.ClaimWriter(_observerId, EventSequenceId.Log);
        _accepted = await _storage.Save(new() { Identifier = _observerId }, EventSequenceId.Log, ObserverWriterToken.New());
    }

    [Fact] void should_not_claim() => _claimed.ShouldEqual(ObserverWriterToken.None);
    [Fact] void should_keep_the_owner_mismatch_outcome() => _accepted.ShouldBeFalse();
}
