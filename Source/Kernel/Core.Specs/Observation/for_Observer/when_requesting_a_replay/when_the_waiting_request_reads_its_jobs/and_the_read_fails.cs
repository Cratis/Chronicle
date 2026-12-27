// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay.when_the_waiting_request_reads_its_jobs;

public class and_the_read_fails : given.a_waiting_request
{
    int _startedWhileFailing;
    bool _waitingWhileFailing;

    void Establish() =>
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(Task.FromResult<Catch<IImmutableList<JobState>>>(new InvalidOperationException()));

    async Task Because()
    {
        await Subscribe();
        await _observer.RunWatchdogAsync();
        _startedWhileFailing = StartedReplays;
        var snapshot = await _observer.GetInformation();
        _waitingWhileFailing = ObserverInformationConverters.ToObserverInformation(snapshot.Definition, snapshot.State).IsReplayWaiting;

        StorageSays(null);
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_not_start_a_replay_while_it_fails() => _startedWhileFailing.ShouldEqual(0);
    [Fact] void should_report_that_the_replay_waits() => _waitingWhileFailing.ShouldBeTrue();
    [Fact] void should_start_the_replay_once_the_read_succeeds() => StartedReplays.ShouldEqual(1);
}
