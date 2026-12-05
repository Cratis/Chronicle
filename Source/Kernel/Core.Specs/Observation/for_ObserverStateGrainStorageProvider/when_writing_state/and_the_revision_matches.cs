// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_ObserverStateGrainStorageProvider.when_writing_state;

public class and_the_revision_matches : given.the_provider
{
    readonly ObserverKey _key = new("observer", "store", "namespace", "event-log");
    readonly ObserverStateRevision _expected = ObserverStateRevision.New();
    readonly ObserverStateRevision _proposed = ObserverStateRevision.New();
    GrainState<ObserverState> _grainState;

    void Establish()
    {
        _grainState = new() { State = new() { Identifier = _key.ObserverId }, ETag = _expected.ToETag() };
        observerStateStorage.Save(Arg.Any<ObserverState>(), _key.EventSequenceId, _expected).Returns(ObserverStateSaveResult.Saved(_proposed));
    }

    Task Because() => provider.WriteStateAsync("state", GrainId.Create("observer", _key.ToString()), _grainState);

    [Fact] void should_advance_the_etag() => _grainState.ETag.ShouldEqual(_proposed.ToETag());
    [Fact] void should_mark_the_record_present() => _grainState.RecordExists.ShouldBeTrue();
}
