// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.given;

/// <summary>
/// Delivers two events in two calls to a projection that collapses event sources, and lets a spec change what the observer
/// answers after the first call.
/// </summary>
public abstract class a_collapsing_projection_whose_subscription_changes_between_deliveries : a_performing_job_step
{
    protected const string FirstAddress = "127.0.0.1:11111@1";
    protected const string SecondAddress = "127.0.0.2:11111@1";
    protected readonly List<string> _addresses = [];
    readonly EventType _eventType = new("some-event", EventTypeGeneration.First);

    /// <summary>
    /// Gets the type of subscriber the observer is subscribed with.
    /// </summary>
    protected virtual Type SubscriberType => typeof(ICollapsingProjectionObserverSubscriber);

    async Task Establish()
    {
        _performState.EventTypes = [_eventType];
        _eventCursor.Current.Returns([EventAt(1UL), EventAt(2UL)]);
        _jobStep.MaxEventsPerBatch = 1;
        _silo.AddProbe<ICollapsingProjectionObserverSubscriber>(key => SubscriberAt<ICollapsingProjectionObserverSubscriber>(ObserverSubscriberKey.Parse(key.ToString()).SiloAddress));
        _silo.AddProbe<IProjectionObserverSubscriber>(key => SubscriberAt<IProjectionObserverSubscriber>(ObserverSubscriberKey.Parse(key.ToString()).SiloAddress));
        _observer.GetSubscription().Returns(SubscriptionAt(FirstAddress));
        await _jobStep.Prepare(new HandleEventsForPartitionArguments(
            _performState.ObserverKey,
            ObserverType.Projection,
            "some-partition",
            0UL,
            ulong.MaxValue,
            EventObservationState.Initial,
            _performState.EventTypes));
    }

    /// <summary>
    /// Called when a call has been delivered.
    /// </summary>
    protected abstract void OnDelivered();

    protected ObserverSubscription SubscriptionAt(string address) =>
        new("observer-id", _performState.ObserverKey, [_eventType], SubscriberType, SiloAddress.FromParsableString(address));

    AppendedEvent EventAt(EventSequenceNumber sequenceNumber) => AppendedEvent.EmptyWithEventType(_eventType) with
    {
        Context = EventContext.Empty with { EventType = _eventType, SequenceNumber = sequenceNumber, EventSourceId = "some-partition" }
    };

    TSubscriber SubscriberAt<TSubscriber>(string address)
        where TSubscriber : class, IObserverPageSubscriber
    {
        var subscriber = Substitute.For<TSubscriber>();
        subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => Handled(address, call.ArgAt<IEnumerable<AppendedEvent>>(1)));
        subscriber.OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => Handled(address, call.Arg<IEnumerable<AppendedEvent>>()));
        return subscriber;
    }

    ObserverSubscriberResult Handled(string address, IEnumerable<AppendedEvent> events)
    {
        _addresses.Add(address);
        OnDelivered();
        return ObserverSubscriberResult.Ok(events.Last().Context.SequenceNumber);
    }
}
