// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_the_live_subscriber_times_out : given.an_observer_with_subscription_for_specific_event_type
{
    protected override Observers CreateObserversConfig() => new() { SubscriberTimeout = 1, WriteCoalescingInterval = 0 };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_record_identity_separately_from_the_timeout_reason(bool responseTimeout)
    {
        const string partition = "partition-marker";
        var subscriberKey = ObserverSubscriberKey.FromObserverKey(_observerKey, partition, SiloAddress.Zero.ToParsableString());
        var transportTimeout = new TimeoutException($"No response from grain '{subscriberKey}'");
        var unanswered = new TaskCompletionSource<ObserverSubscriberResult>();
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(responseTimeout ? Task.FromException<ObserverSubscriberResult>(transportTimeout) : unanswered.Task);
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reducer };
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 42UL, LastHandledEventSequenceNumber = 41UL };

        try
        {
            await _observer.Handle(partition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL)]);
        }
        finally
        {
            unanswered.TrySetCanceled();
        }

        var attempt = _failedPartitionsState.Partitions.Single().LastAttempt;
        attempt.Kind.ShouldEqual(FailureKind.Timeout);
        var messages = attempt.Messages.ToArray();
        var type = _definitionStorage.State.Type;
        var key = _observerKey;
        foreach (var expected in new[] { key.ObserverId.Value, type.ToString(), key.EventStore.Value, key.Namespace.Value }) messages[1].ShouldContain(expected);
        Assert.DoesNotContain(partition, messages[1]);
        if (responseTimeout)
        {
            string.IsNullOrWhiteSpace(messages[0]).ShouldBeFalse();
            Assert.All(messages, message => Assert.DoesNotContain(partition, message));
        }
        else
        {
            messages[0].ShouldEqual(new SubscriberCallTimedOut(partition, TimeSpan.FromSeconds(1)).Message);
        }
    }
}
