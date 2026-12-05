// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateStorage;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_stamping_an_observer_owned_by_another_sequence(ReplicaSetMongoDBFixture fixture) : given.a_real_observer_state_storage(fixture)
{
    static readonly ObserverId _observerId = "seen";
    static readonly DateTimeOffset _seen = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);
    static readonly DateTimeOffset _attempted = new(2026, 11, 10, 10, 0, 0, TimeSpan.Zero);
    static readonly DateTimeOffset _started = new(2026, 11, 19, 10, 0, 0, TimeSpan.Zero);

    IReadOnlyDictionary<ObserverId, DateTimeOffset> _lastSeen;
    bool _saved;

    async Task Establish()
    {
        (await _storage.Save(new() { Identifier = _observerId }, EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        await _storage.SaveLastSeenAt(_observerId, _seen, EventSequenceId.Log);
    }

    async Task Because()
    {
        _saved = await _storage.SaveLastSeenAt(_observerId, _attempted, EventSequenceId.Outbox);
        _lastSeen = await _storage.GetLastSeenAt([_observerId], _started);
    }

    [Fact] void should_reject_the_stamp() => _saved.ShouldBeFalse();
    [Fact] void should_keep_the_original_stamp() => _lastSeen[_observerId].ShouldEqual(_seen);
}
