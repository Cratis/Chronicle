// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// A catch-up refused admission acquires nothing, so an overlapping catch-up that is admitted must neither wait for it nor
/// adopt its outcome (Cratis/Chronicle#7007).
/// </summary>
public class when_catching_up_while_an_earlier_catch_up_is_refused_admission : given.an_observer_with_subscription
{
    readonly given.grain_turns _turns = new();
    readonly TaskCompletionSource<IDisposable?> _earlierAdmission = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<IDisposable?> _laterAdmission = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly IDisposable _lease = Substitute.For<IDisposable>();

    protected override ICatchUpAdmission CreateCatchUpAdmission()
    {
        var admission = Substitute.For<ICatchUpAdmission>();
        admission.TryAdmit(Arg.Any<ObserverKey>(), Arg.Any<int>(), Arg.Any<ulong>()).Returns(_ => _earlierAdmission.Task, _ => _laterAdmission.Task);
        return admission;
    }

    void Establish()
    {
        _jobsManager
            .GetJobs(Arg.Any<JobQuery>())
            .Returns(Task.FromResult<IImmutableList<JobState>>(ImmutableList<JobState>.Empty));
        _jobsManager.ClearReceivedCalls();
    }

    void Because()
    {
        var earlier = _turns.Call(() => _observer.CatchUp());
        var later = _turns.Call(() => _observer.CatchUp());
        _turns.RunUntilIdle();

        _earlierAdmission.SetResult(null);
        _turns.RunUntilIdle();

        _laterAdmission.SetResult(_lease);
        _turns.Complete(earlier, later);
    }

    [Fact]
    async Task should_start_one_catch_up_job() =>
        await _jobsManager.Received(1).Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>());

    [Fact] void should_release_the_admission() => _lease.Received(1).Dispose();
}
