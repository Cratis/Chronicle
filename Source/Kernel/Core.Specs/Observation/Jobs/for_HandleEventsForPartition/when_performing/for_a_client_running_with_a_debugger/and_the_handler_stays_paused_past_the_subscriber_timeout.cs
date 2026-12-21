// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing.for_a_client_running_with_a_debugger;

/// <summary>
/// The handler answers after the configured one-second subscriber timeout, the way a handler a developer steps through does.
/// </summary>
public class and_the_handler_stays_paused_past_the_subscriber_timeout : given.a_job_step_delivering_to_a_debugged_client
{
    Catch<JobStepResult> _result;

    void Establish() =>
        _client.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(async _ =>
            {
                await Task.Delay(TimeSpan.FromMilliseconds(1500), TimeProvider.System);
                return ObserverSubscriberResult.Ok(first_event_sequence_number);
            });

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_deliver_the_events_once() =>
        _ = _client.Received(1).OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());

    [Fact]
    void should_complete_the_step_without_a_timeout_to_retry() =>
        _result.Match(result => !result.TryGetError(out _) && !TransientTimeouts.TryGetTransientFailure(result, new JsonSerializerOptions(), out _), _ => false).ShouldBeTrue();

    [Fact]
    void should_not_report_the_partition_as_failed() =>
        _observer.DidNotReceive().PartitionFailed(
            Arg.Any<Key>(),
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<IEnumerable<string>>(),
            Arg.Any<string>(),
            Arg.Any<FailureKind>());
}
