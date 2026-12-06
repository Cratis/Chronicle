// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_ObserverStateGrainStorageProvider;

public class when_reading_missing_state : given.the_provider
{
    readonly GrainId _grainId = GrainId.Create("type", "key");
    readonly IGrainState<ObserverState> _state = new GrainState<ObserverState> { State = new(), RecordExists = true };

    void Establish() => observerStateStorage.GetVersioned(Arg.Any<ObserverId>()).Returns(new VersionedObserverState(ObserverState.Empty, ObserverStateRevision.Absent));

    async Task Because() => await provider.ReadStateAsync("name", _grainId, _state);

    [Fact] void should_report_that_no_record_exists() => _state.RecordExists.ShouldBeFalse();
    [Fact] void should_preserve_the_missing_record_identifier() => _state.State.Identifier.ShouldEqual(ObserverId.Unspecified);
    [Fact] void should_load_default_running_state() => _state.State.RunningState.ShouldEqual(ObserverRunningState.Unknown);
    [Fact] async Task should_check_the_store_initialization_marker() => await eventStoreStorage.Received(1).AreObserversInitialized();
    [Fact] async Task should_not_write_observer_state() => await observerStateStorage.DidNotReceive().Save(Arg.Any<ObserverState>(), Arg.Any<Concepts.EventSequences.EventSequenceId>(), Arg.Any<ObserverStateRevision>());
    [Fact] void should_leave_initialization_absent() => _state.State.Initialization.ShouldBeNull();
    [Fact] void should_leave_control_absent() => _state.State.TypeSetControl.ShouldBeNull();
}
