// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.for_a_client_running_with_a_debugger;

/// <summary>
/// The handler answers after the configured one-second subscriber timeout, the way a handler a developer steps through does.
/// </summary>
public class and_the_handler_stays_paused_past_the_subscriber_timeout : given.a_sweep_delivering_to_a_debugged_client
{
    ObserverSubscriberContext _context;

    void Establish() =>
        _client.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(async call =>
            {
                _context = call.Arg<ObserverSubscriberContext>();
                await Task.Delay(TimeSpan.FromMilliseconds(1500), TimeProvider.System);
                return ObserverSubscriberResult.Ok(1UL);
            });

    async Task Because()
    {
        await PrepareStep();
        await _jobStep.InvokePerformStep(_performState);
    }

    [Fact] void should_deliver_the_events_once() =>
        _ = _client.Received(1).OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_not_give_the_delivery_a_deadline() => _context.DeliverBy.ShouldBeNull();
    [Fact] void should_have_the_subscriber_give_up_before_the_response_ceiling() =>
        (_context.AbandonAt < DateTimeOffset.UtcNow + ObserverSubscriberResponseTimeout.Ceiling).ShouldBeTrue();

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
