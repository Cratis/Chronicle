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
    readonly TaskCompletionSource _heldAdmission = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly List<IDisposable> _leases = [];
    readonly TaskCompletionSource _heldStart = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly List<(JobId Job, ulong? Epoch)> _started = [];
    bool _firstJobRegistered;

    protected override ICatchUpAdmission CreateCatchUpAdmission()
    {
        var admission = Substitute.For<ICatchUpAdmission>();
        admission.TryAdmit(Arg.Any<ObserverKey>(), Arg.Any<int>(), Arg.Any<ulong>()).Returns(async _ =>
        {
            var lease = Substitute.For<IDisposable>();
            _leases.Add(lease);
            await _heldAdmission.Task;
            return (IDisposable?)lease;
        });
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

    async Task Because()
    {
        var earlier = _observer.CatchUp();
        var later = _observer.CatchUp();
        _heldAdmission.SetResult();
        await Task.WhenAny(Task.WhenAll(earlier, later), Task.Delay(TimeSpan.FromMilliseconds(500)));

        var (job, epoch) = _started[0];
        _firstJobRegistered = await _observer.RegisterCatchingUpPartitions(job, epoch, [(Key)"partition"]);
        _heldStart.SetResult();
        await Task.WhenAll(earlier, later);
    }

    [Fact] void should_start_one_catch_up_job() => _started.Count.ShouldEqual(1);
    [Fact] void should_let_the_started_job_register_its_scope() => _firstJobRegistered.ShouldBeTrue();

    [Fact]
    void should_release_both_admissions()
    {
        _leases.Count.ShouldEqual(2);
        foreach (var lease in _leases) lease.Received(1).Dispose();
    }
}
