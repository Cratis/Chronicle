// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateStorage;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_stamping_an_observer_without_state(ReplicaSetMongoDBFixture fixture) : given.a_real_observer_state_storage(fixture)
{
    static readonly ObserverId _observerId = "no-record";
    static readonly DateTimeOffset _seen = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);
    static readonly DateTimeOffset _started = new(2026, 11, 19, 10, 0, 0, TimeSpan.Zero);

    IReadOnlyDictionary<ObserverId, DateTimeOffset> _lastSeen;
    bool _saved;

    async Task Because()
    {
        _saved = await _storage.SaveLastSeenAt(_observerId, _seen, EventSequenceId.Log);
        _lastSeen = await _storage.GetLastSeenAt([_observerId], _started);
    }

    [Fact] void should_reject_the_stamp() => _saved.ShouldBeFalse();
    [Fact] void should_not_report_a_stamp_for_the_observer() => _lastSeen.ContainsKey(_observerId).ShouldBeFalse();
}
