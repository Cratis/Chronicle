// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.InMemory.Observation.for_ObserverStateStorage.when_round_tripping;

/// <summary>
/// A claim granted before its job started has no job, and that job may be running. A claim of a catch-up that got no job
/// names the empty job id. The two must stay apart when they are stored (#7139).
/// </summary>
public class with_observer_wide_claims_without_a_job : Specification
{
    ObserverStateStorage _storage;
    ObserverState _withoutJob;
    ObserverState _withEmptyJobId;

    void Establish() => _storage = new();

    async Task Because()
    {
        _withoutJob = await SaveAndGet(StateWith("without-job", null));
        _withEmptyJobId = await SaveAndGet(StateWith("with-empty-job-id", JobId.NotSet));
    }

    [Fact] void should_keep_a_claim_without_a_job() => _withoutJob.ObserverWideClaim.Job.ShouldBeNull();
    [Fact] void should_keep_a_claim_naming_the_empty_job_id() => _withEmptyJobId.ObserverWideClaim.Job.ShouldEqual(JobId.NotSet);

    void Destroy() => _storage.Dispose();

    static ObserverState StateWith(string observer, JobId? job) => ObserverState.Empty with
    {
        Identifier = observer,
        ObserverWideClaim = new(ClaimHolderKind.ObserverCatchUp, job, new(7), 50, []),
        OwnershipRevision = new(7)
    };

    async Task<ObserverState> SaveAndGet(ObserverState state)
    {
        (await _storage.Save(state, Concepts.EventSequences.EventSequenceId.Log, ObserverStateRevision.Absent)).Outcome.ShouldEqual(ObserverStateSaveOutcome.Saved);
        return await _storage.Get(state.Identifier);
    }
}
