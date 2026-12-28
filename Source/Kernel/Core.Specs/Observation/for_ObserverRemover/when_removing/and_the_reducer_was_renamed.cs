// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Observation.Reducers;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.InMemory.Observation.Reducers;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_ObserverRemover.when_removing;

public class and_the_reducer_was_renamed : given.all_dependencies
{
    static readonly ObserverKey _newObserver = new("renamed-reducer", _eventStore, _firstNamespace, EventSequenceId.Log);
    IClusterReleases _releases;
    PartitionRebuildEligibility _before;
    PartitionRebuildEligibility _after;

    async Task Establish()
    {
        ForgetObserverRegistration();
        var reducers = new ReducerDefinitionsStorage();
        _eventStoreStorage.Reducers.Returns(reducers);
        var definition = new ReducerDefinition(_observerId.Value, EventSequenceId.Log, [], "the-read-model", true, []);
        await reducers.Save(definition);
        await reducers.Save(definition with { Identifier = _newObserver.ObserverId.Value });
        var sink = Substitute.For<ISink>();
        sink.SupportsIsolatedReplace.Returns(true);
        _firstNamespaceStorage.Sinks.GetWithoutProvisioning(Arg.Any<ReadModelDefinition>()).Returns(sink);
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.SettleWrites, 1)], 0, 0));
        _before = await PartitionRebuildEligibility.For(_newObserver, _storage, _releases);
    }

    async Task Because()
    {
        await Remove();
        _after = await PartitionRebuildEligibility.For(_newObserver, _storage, _releases);
    }

    [Fact] void should_initially_refuse_a_partition_rebuild() => _before.IsEligible.ShouldBeFalse();
    [Fact] void should_allow_a_partition_rebuild_after_removing_the_old_reducer() => _after.IsEligible.ShouldBeTrue();
}
