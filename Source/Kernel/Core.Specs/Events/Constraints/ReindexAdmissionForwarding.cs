// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Observation;
using Cratis.Monads;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Lets specs that substitute the jobs manager keep observing the jobs that reindex admission starts.
/// </summary>
public static class ReindexAdmissionForwarding
{
    public static void ForwardReindexAdmissionTo(this IGrainFactory grainFactory, IJobsManager jobsManager)
    {
        var admission = CreateAdmission(jobsManager);
        grainFactory.GetGrain<IConstraintReindexAdmission>(Arg.Any<string>(), Arg.Any<string?>()).Returns(admission);
    }

    public static void ForwardReindexAdmissionTo(this IGrainFactory grainFactory, IJobsManager jobsManager, EventSequenceKey key)
    {
        var admission = CreateAdmission(jobsManager);
        string primaryKey = key;
        grainFactory.GetGrain<IConstraintReindexAdmission>(primaryKey, Arg.Any<string?>()).Returns(admission);
    }

    static IConstraintReindexAdmission CreateAdmission(IJobsManager jobsManager)
    {
        var admission = Substitute.For<IConstraintReindexAdmission>();
        admission.Request(Arg.Any<ReindexConstraintsRequest>()).Returns(call => CoordinatorFor(call.Arg<ReindexConstraintsRequest>()).Request(call.Arg<ReindexConstraintsRequest>()));
        admission.Admit(Arg.Any<ReindexConstraintsRequest>()).Returns(call => CoordinatorFor(call.Arg<ReindexConstraintsRequest>()).Admit(call.Arg<ReindexConstraintsRequest>()));
        return admission;

        ConstraintReindexAdmissionCoordinator CoordinatorFor(ReindexConstraintsRequest request) => new(
            request.EventSequenceId,
            jobsManager,
            async () => Catch<IImmutableList<JobState>>.Success(await jobsManager.GetOutstandingJobsOf<IReindexConstraints>()),
            () => Task.FromResult<IEnumerable<IConstraintDefinition>>([]),
            NullLogger.Instance);
    }
}
