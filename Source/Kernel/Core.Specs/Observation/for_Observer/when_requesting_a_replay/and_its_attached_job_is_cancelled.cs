// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

public class and_its_attached_job_is_cancelled : given.an_unsubscribed_projection
{
    ObserverWideClaim _attachedClaim;

    async Task Establish()
    {
        (await _observer.RequestReplay()).ShouldEqual(ReplayRequestOutcome.Pending);
        await Subscribe();
        _attachedClaim = _stateStorage.State.ObserverWideClaim!;
        _attachedClaim.Job.ShouldNotBeNull();
        _attachedClaim.Job.ShouldNotEqual(JobId.NotSet);
    }

    Task Because() => _observer.ReplayCancelled(_attachedClaim.Epoch.Value, _attachedClaim.Job!);

    [Fact] void should_end_the_replay() => _stateStorage.State.IsReplaying.ShouldBeFalse();
}
