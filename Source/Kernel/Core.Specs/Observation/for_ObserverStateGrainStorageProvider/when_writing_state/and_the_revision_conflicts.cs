// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Orleans.Storage;

namespace Cratis.Chronicle.Observation.for_ObserverStateGrainStorageProvider.when_writing_state;

public class and_the_revision_conflicts : given.the_provider
{
    readonly ObserverKey _key = new("observer", "store", "namespace", "event-log");
    readonly ObserverStateRevision _expected = ObserverStateRevision.New();
    readonly ObserverStateRevision _proposed = ObserverStateRevision.New();
    GrainState<ObserverState> _grainState;
    Exception? _error;

    void Establish()
    {
        _grainState = new() { State = new() { Identifier = _key.ObserverId }, ETag = _expected.ToETag() };
        observerStateStorage.Save(Arg.Any<ObserverState>(), _key.EventSequenceId, _expected).Returns(ObserverStateSaveResult.Conflict);
        observerStateStorage.GetVersioned(_key.ObserverId).Returns(new VersionedObserverState(_grainState.State, _proposed));
    }

    async Task Because() => _error = await Catch.Exception(() => provider.WriteStateAsync("state", GrainId.Create("observer", _key.ToString()), _grainState));

    [Fact] void should_throw_an_inconsistent_state_error() => _error.ShouldBeOfExactType<InconsistentStateException>();
    [Fact] void should_keep_the_previous_etag() => _grainState.ETag.ShouldEqual(_expected.ToETag());
}
