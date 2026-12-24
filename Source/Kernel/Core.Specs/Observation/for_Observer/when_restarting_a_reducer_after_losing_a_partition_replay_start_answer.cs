// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_restarting_a_reducer_after_losing_a_partition_replay_start_answer : given.an_observer_that_lost_a_partition_replay_start_answer
{
    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reducer };
        await _definitionStorage.WriteStateAsync();
        _clusterReleases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.SettleWrites, 1)], 0, 0));

        var reducer = new ReducerDefinition(_observerId.Value, EventSequenceId.Log, [], "the-read-model", true, []);
        _eventStoreStorage.Reducers.Get(Arg.Any<ReducerId>()).Returns(Task.FromResult(reducer));
        _eventStoreStorage.Reducers.GetAll().Returns(Task.FromResult<IEnumerable<ReducerDefinition>>([reducer]));
        var sink = Substitute.For<ISink>();
        _eventStoreNamespaceStorage.Sinks.GetWithoutProvisioning(Arg.Any<ReadModelDefinition>()).Returns(Task.FromResult(sink));
        sink.GetLastHandledPosition(Arg.Any<Key>()).Returns(Task.FromResult(LastHandledPosition.At(45UL)));
    }

    Task Because() => LoseStartAnswerAndRestart();

    [Fact] void should_hold_the_partition_before_restart() => _heldBeforeRestart.ShouldBeTrue();
    [Fact] void should_fail_the_partition_after_the_position_of_the_row() => _failedPartitionsStorage.State.Partitions.Single().LastAttempt.SequenceNumber.ShouldEqual((EventSequenceNumber)46UL);
    [Fact] void should_release_the_hold_after_recording_the_failure() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_not_start_catch_up_at_the_advanced_shared_cursor() => CheckDidNotStartCatchupJob();
}
