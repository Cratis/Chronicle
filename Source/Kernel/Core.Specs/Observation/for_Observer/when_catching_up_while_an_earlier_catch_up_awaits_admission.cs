// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// Admission is awaited before a catch-up acquires its job, so two catch-ups can both pass the check for an acquisition in
/// flight. Only one may start a job: a second one takes the delivery scope from the first, whose registration is then
/// refused (Cratis/Chronicle#7007).
/// </summary>
public class when_catching_up_while_an_earlier_catch_up_awaits_admission : given.an_observer_with_subscription
{
    readonly given.grain_turns _turns = new();
    readonly TaskCompletionSource<IDisposable?> _earlierAdmission = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<IDisposable?> _laterAdmission = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly IDisposable _earlierLease = Substitute.For<IDisposable>();
    readonly IDisposable _laterLease = Substitute.For<IDisposable>();
    readonly TaskCompletionSource _heldStart = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly List<(JobId Job, ulong? Epoch)> _started = [];
    int _startedBeforeLaterAdmission;
    bool _firstJobRegistered;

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
        _jobsManager
            .Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(async call =>
            {
                var job = JobId.New();
                _started.Add((job, call.Arg<CatchUpObserverRequest>().OwnershipEpoch));
                await _heldStart.Task;
                return Result<JobId, StartJobError>.Success(job);
            });
    }

    void Because()
    {
        var earlier = _turns.Call(() => _observer.CatchUp());
        var later = _turns.Call(() => _observer.CatchUp());
        _turns.RunUntilIdle();

        _earlierAdmission.SetResult(_earlierLease);
        _turns.RunUntilIdle();
        _startedBeforeLaterAdmission = _started.Count;

        _laterAdmission.SetResult(_laterLease);
        _turns.RunUntilIdle();

        var (job, epoch) = _started[0];
        _turns.Complete(_turns.Call(async () => _firstJobRegistered = await _observer.RegisterCatchingUpPartitions(job, epoch, [(Key)"partition"])));

        _heldStart.SetResult();
        _turns.Complete(earlier, later);
    }

    [Fact] void should_be_starting_the_first_job_when_the_later_catch_up_is_admitted() => _startedBeforeLaterAdmission.ShouldEqual(1);
    [Fact] void should_start_one_catch_up_job() => _started.Count.ShouldEqual(1);
    [Fact] void should_let_the_started_job_register_its_scope() => _firstJobRegistered.ShouldBeTrue();
    [Fact] void should_release_the_earlier_admission() => _earlierLease.Received(1).Dispose();
    [Fact] void should_release_the_later_admission() => _laterLease.Received(1).Dispose();
}
