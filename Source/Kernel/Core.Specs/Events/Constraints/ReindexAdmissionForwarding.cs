// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Lets specs that substitute the jobs manager keep observing the jobs that reindex admission starts.
/// </summary>
public static class ReindexAdmissionForwarding
{
    public static void ForwardReindexAdmissionTo(this IGrainFactory grainFactory, IJobsManager jobsManager)
    {
        var admission = Substitute.For<IConstraintReindexAdmission>();
        admission.Request(Arg.Any<ReindexConstraintsRequest>()).Returns(call =>
        {
            var request = call.Arg<ReindexConstraintsRequest>();
            return new ConstraintReindexAdmissionCoordinator(
                request.EventSequenceId,
                jobsManager,
                () => Task.FromResult<IEnumerable<IConstraintDefinition>>([]),
                NullLogger.Instance).Request(request);
        });
        grainFactory.GetGrain<IConstraintReindexAdmission>(Arg.Any<string>(), Arg.Any<string?>()).Returns(admission);
    }
}
