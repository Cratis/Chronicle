// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.System;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_preparing_steps;

/// <summary>
/// The earlier release would limit the retry of a failed step to the end of the replay, and such a retry never rebuilds a read model.
/// </summary>
public class and_a_server_runs_an_earlier_release : given.a_replay_observer_job
{
    IImmutableList<JobStepDetails> _steps;

    void Establish()
    {
        _request = _request with { ObserverType = ObserverType.Reducer };
        _clusterReleases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.WholeReplayEnd, 1), (new SemanticVersion(19, 278, 1), 1)], 0, 0));
        _keyIndex.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(_ => CreateKeys((Key)"partition-1"));
    }

    async Task Because() => _steps = await _job.PrepareStepsForTesting(_request);

    [Fact] void should_not_limit_the_step() => ((HandleEventsForPartitionArguments)_steps.Single().Request).EndEventSequenceNumber.ShouldEqual(EventSequenceNumber.Max);
}
