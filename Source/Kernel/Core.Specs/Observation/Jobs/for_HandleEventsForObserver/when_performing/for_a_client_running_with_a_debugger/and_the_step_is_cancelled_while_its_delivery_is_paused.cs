// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.for_a_client_running_with_a_debugger;

/// <summary>
/// Stopping the sweep, as a kernel shutdown does, must not stay stuck behind a handler paused on a breakpoint.
/// </summary>
public class and_the_step_is_cancelled_while_its_delivery_is_paused : given.a_sweep_delivering_to_a_debugged_client
{
    readonly CancellationTokenSource _cancellation = new();
    readonly TaskCompletionSource<ObserverSubscriberResult> _paused = new();
    readonly TaskCompletionSource _delivering = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Catch<JobStepResult> _result;

    void Establish() =>
        _client.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(_ =>
        {
            _delivering.TrySetResult();
            return _paused.Task;
        });

    async Task Because()
    {
        await PrepareStep();
        var perform = _jobStep.InvokePerformStep(_performState, _cancellation.Token);
        await _delivering.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        await _cancellation.CancelAsync();
        _result = await perform.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    void Destroy() => _paused.TrySetCanceled();

    [Fact] void should_end_the_step_as_cancelled() => _result.Match(result => result.TryGetError(out var error) && error.Cancelled, _ => false).ShouldBeTrue();

    [Fact]
    void should_not_report_the_partition_as_failed() =>
        _observer.DidNotReceive().PartitionFailed(
            Arg.Any<Key>(),
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<IEnumerable<string>>(),
            Arg.Any<string>(),
            Arg.Any<FailureKind>(),
            Arg.Any<FailedPartitionId?>(),
            Arg.Any<Guid?>(),
            Arg.Any<WebhookDeliveryFailurePolicy>());
}
