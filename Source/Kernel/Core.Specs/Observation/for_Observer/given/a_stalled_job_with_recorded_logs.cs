// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.for_JobsManagerExtensions.given;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class a_stalled_job_with_recorded_logs : an_observer_with_a_stalled_job
{
    protected readonly RecordingObserverJobLogger<Observer> _logs = new();

    protected override ObserverKey _observerKey => new(_observerId, "observer-event-store", "observer-namespace", EventSequenceId.Log);

    protected override ILogger<Observer> CreateLogger() => _logs;

    void Establish()
    {
        _job.Type = new JobType("stored-catch-up-job");
        _logs.Clear();
    }
}
