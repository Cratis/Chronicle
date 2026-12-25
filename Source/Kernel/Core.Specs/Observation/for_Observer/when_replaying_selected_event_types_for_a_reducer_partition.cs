// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_replaying_selected_event_types_for_a_reducer_partition : given.an_observer
{
    static readonly Key _partition = "some-partition";
    static readonly EventType _selected = new("selected", 1);
    static readonly EventType _other = new("other", 1);
    ISink _sink;

    void Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reducer, EventTypes = [_selected, _other] };
        _clusterReleases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.SettleWrites, 1)], 0, 0));
        var reducer = new ReducerDefinition(_observerId.Value, EventSequenceId.Log, [], "the-read-model", true, []);
        _eventStoreStorage.Reducers.Get(Arg.Any<ReducerId>()).Returns(Task.FromResult(reducer));
        _eventStoreStorage.Reducers.GetAll().Returns(Task.FromResult<IEnumerable<ReducerDefinition>>([reducer]));
        _sink = Substitute.For<ISink>();
        _eventStoreNamespaceStorage.Sinks.GetWithoutProvisioning(Arg.Any<ReadModelDefinition>()).Returns(Task.FromResult(_sink));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_replay_every_event_type_only_when_the_read_model_can_be_rebuilt(bool canBeRebuilt)
    {
        _sink.SupportsIsolatedReplace.Returns(canBeRebuilt);

        await _observer.ReplayPartition(_partition, [_selected]);

        await _jobsManager.Received(1).Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(
            Arg.Is<ReplayObserverPartitionRequest>(_ => _.ReplaysAllEventTypes == canBeRebuilt && _.EventTypes.Count() == (canBeRebuilt ? 2 : 1)));
    }
}
