// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_reconciling_subscription;

public class and_a_partition_replay_is_awaiting_admission : given.an_observer
{
    readonly TaskCompletionSource _admitting = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<Result<JobId, StartJobError>> _admitted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    ObserverSubscription _subscription = null!;

    async Task Establish()
    {
        await _observer.Subscribe<NullObserverSubscriber>(ObserverType.Projection, [EventType.Unknown], SiloAddress.Zero);
        _subscription = await _observer.GetSubscription();
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(_ =>
            {
                _admitting.TrySetResult();
                return _admitted.Task;
            });
    }

    async Task Because()
    {
        var replay = _observer.ReplayPartition("partition");
        try
        {
            await _admitting.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
            await _observer.ReconcileSubscription<NullObserverSubscriber>(ObserverType.Projection, [new EventType("new-event", EventTypeGeneration.First)], SiloAddress.Zero, false);
        }
        finally
        {
            _admitted.TrySetResult(Result<JobId, StartJobError>.Success(JobId.New()));
            await replay.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        }
    }

    [Fact] async Task should_leave_the_existing_subscription_in_place() => (await _observer.GetSubscription()).ShouldBeSame(_subscription);
}
