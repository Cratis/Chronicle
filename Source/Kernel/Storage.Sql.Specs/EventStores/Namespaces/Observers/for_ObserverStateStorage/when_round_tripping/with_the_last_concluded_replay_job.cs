// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage.when_round_tripping;

public class with_the_last_concluded_replay_job : given.an_observer_state_storage
{
    readonly JobId _job = JobId.New();
    KernelObserverState _saved;
    KernelObserverState _renamed;

    async Task Because()
    {
        var state = new KernelObserverState { Identifier = "observer", LastConcludedReplayJob = _job };
        (await _storage.Save(state, EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        _saved = await _storage.Get(state.Identifier);
        await _storage.Rename(state.Identifier, "renamed");
        _renamed = await _storage.Get("renamed");
    }

    [Fact] void should_restore_the_concluded_replay_job() => _saved.LastConcludedReplayJob.ShouldEqual(_job);
    [Fact] void should_keep_the_concluded_replay_job_on_rename() => _renamed.LastConcludedReplayJob.ShouldEqual(_job);
}
