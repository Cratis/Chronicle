// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// An observer with an event waiting at its position. Every catch-up job it starts is recorded, and stays listed as running
/// the way a job is while it prepares its steps.
/// </summary>
public class an_observer_behind_with_recorded_catch_up_jobs : an_observer_with_subscription
{
    protected readonly grain_turns _turns = new();
    protected readonly List<(JobId Job, CatchUpObserverRequest Request)> _started = [];
    protected Func<int, Task> _starting = _ => Task.CompletedTask;

    void Establish()
    {
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)10UL);
        _eventSequence
            .GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns((EventSequenceNumber)5UL);
        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(_ => Task.FromResult<IImmutableList<JobState>>(
            _started.Select(started => new JobState { Id = started.Job, Status = JobStatus.Running, Request = started.Request }).ToImmutableList()));
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>()).Returns(async call =>
        {
            var job = JobId.New();
            _started.Add((job, call.Arg<CatchUpObserverRequest>()));
            await _starting(_started.Count);
            return Result<JobId, StartJobError>.Success(job);
        });
    }

    protected Task CatchUp() => _turns.Call(_observer.CatchUp);

    /// <summary>
    /// Registers the scope of a started job under a claim the observer does not hold.
    /// </summary>
    /// <param name="index">The index of the started job.</param>
    /// <returns>Whether the registration was accepted.</returns>
    protected bool RegisterWithoutItsClaim(int index) => Register(index, _started[index].Request.OwnershipEpoch!.Value + 100);

    protected bool RegisterWithItsClaim(int index) => Register(index, _started[index].Request.OwnershipEpoch);

    bool Register(int index, ulong? epoch)
    {
        var accepted = false;
        _turns.Complete(_turns.Call(async () => accepted = await _observer.RegisterCatchingUpPartitions(_started[index].Job, epoch, [(Key)"partition"])));
        return accepted;
    }
}
