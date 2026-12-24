// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Storage.Observation;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateConverters.when_round_tripping;

/// <summary>
/// A claim granted before its job started has no job, and that job may be running. A claim of a catch-up that got no job
/// names the empty job id. The two must stay apart when they are stored (#7139).
/// </summary>
public class with_observer_wide_claims_without_a_job : Specification
{
    KernelObserverState _withoutJob;
    KernelObserverState _withEmptyJobId;

    void Because()
    {
        _withoutJob = RoundTrip(StateWith("without-job", null));
        _withEmptyJobId = RoundTrip(StateWith("with-empty-job-id", JobId.NotSet));
    }

    [Fact] void should_keep_a_claim_without_a_job() => _withoutJob.ObserverWideClaim.Job.ShouldBeNull();
    [Fact] void should_keep_a_claim_naming_the_empty_job_id() => _withEmptyJobId.ObserverWideClaim.Job.ShouldEqual(JobId.NotSet);

    static KernelObserverState StateWith(string observer, JobId? job) => KernelObserverState.Empty with
    {
        Identifier = observer,
        ObserverWideClaim = new(ClaimHolderKind.ObserverCatchUp, job, new(7), 50, []),
        OwnershipRevision = new(7)
    };

    static KernelObserverState RoundTrip(KernelObserverState state) =>
        BsonSerializer.Deserialize<ObserverState>(state.ToMongoDB().ToBsonDocument()).ToKernel();
}
