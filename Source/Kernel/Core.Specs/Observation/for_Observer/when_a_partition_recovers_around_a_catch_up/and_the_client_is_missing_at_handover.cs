// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

public class and_the_client_is_missing_at_handover : given.a_failing_partition_during_a_catch_up_walk
{
    static readonly ConnectedClient _client = new() { ConnectionId = "connection", Version = "1.0.0" };
    bool _startedWithoutClient;

    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Owner = ObserverOwner.Client };
        _observer.SetSubscription(subscription with { Arguments = _client });
        await StartWalk();
        await RetrySucceeds();
        Append(9UL, Partition);
        Append(12UL, "other");
        _observer.SetSubscription(subscription);
        await ConcludeWalk();
        _startedWithoutClient = _partitionCatchUps.Count != 0;
    }

    async Task Because()
    {
        _observer.SetSubscription(subscription with { Arguments = _client });
        Append(14UL, "other");
        await StartWalk();
        await _observer.CaughtUp(_walks[^1].Job, 14UL, 14UL);
    }

    [Fact] void should_not_start_the_partition_catch_up_without_a_client() => _startedWithoutClient.ShouldBeFalse();

    [Fact] void should_settle_the_old_skip_even_when_the_new_walk_starts_after_it()
    {
        _walks[^1].Request.FromEventSequenceNumber.ShouldEqual((EventSequenceNumber)13UL);
        var catchUp = Assert.Single(_partitionCatchUps);
        catchUp.Key.ShouldEqual((Key)Partition);
        catchUp.FromSequenceNumber.ShouldEqual((EventSequenceNumber)8UL);
    }
}
