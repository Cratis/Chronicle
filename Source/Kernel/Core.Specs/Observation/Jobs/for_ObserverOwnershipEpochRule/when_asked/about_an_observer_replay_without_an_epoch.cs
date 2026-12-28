// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ObserverOwnershipEpochRule.when_asked;

public class about_an_observer_replay_without_an_epoch : given.a_rule
{
    bool _admittedWhileARequestedReplayWaits;
    bool _admittedOnceItRuns;

    async Task Because()
    {
        _persisted = _persisted with
        {
            IsReplaying = true,
            ObserverWideClaim = new(ClaimHolderKind.ObserverReplay, JobId.NotSet, new(4), EventSequenceNumber.First, [])
        };
        _admittedWhileARequestedReplayWaits = await Ask(ObserverReplay(null));

        _persisted = _persisted with { ObserverWideClaim = _persisted.ObserverWideClaim! with { Job = JobId.New() } };
        _admittedOnceItRuns = await Ask(ObserverReplay(null));
    }

    [Fact] void should_refuse_it_while_a_requested_replay_waits_for_its_job() => _admittedWhileARequestedReplayWaits.ShouldBeFalse();
    [Fact] void should_admit_it_otherwise() => _admittedOnceItRuns.ShouldBeTrue();
}
