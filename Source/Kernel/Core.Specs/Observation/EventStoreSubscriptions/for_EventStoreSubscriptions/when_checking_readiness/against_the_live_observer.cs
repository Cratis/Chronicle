// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_checking_readiness;

public class against_the_live_observer
{
    readonly EventStoreSubscriptionDefinition _definition = new("subscription", "source", [new EventType("customer", 3)])
    {
        GenerationDelivery = EventGenerationDelivery.Pinned
    };

    [Theory]
    [InlineData("wrong pin")]
    [InlineData("wrong delivery mode")]
    [InlineData("unsubscribed")]
    [InlineData("wrong subscriber")]
    [InlineData("wrong target")]
    [InlineData("setup incomplete")]
    public async Task should_wait_until_the_live_installation_matches(string mismatch)
    {
        var (observer, history, readiness, installation) = SetUp();
        var sequence = history.Commit(_definition);
        await history.Store.Save(_definition);
        observer.GetSubscription().Returns(mismatch switch
        {
            "wrong pin" => installation with { EventTypes = [new EventType("customer", 1)] },
            "wrong delivery mode" => installation with { GenerationDelivery = EventGenerationDelivery.Compatibility },
            "unsubscribed" => ObserverSubscription.Unsubscribed,
            "wrong subscriber" => installation with { SubscriberType = typeof(IObserverSubscriber) },
            "wrong target" => installation with { Arguments = "other" },
            _ => installation
        });
        observer.IsSubscriptionEstablished().Returns(mismatch != "setup incomplete");

        var before = await readiness.Wait(_definition.Identifier, TimeSpan.Zero, sequence, _definition);

        observer.GetSubscription().Returns(installation);
        observer.IsSubscriptionEstablished().Returns(true);
        var after = await readiness.Wait(_definition.Identifier, TimeSpan.Zero, sequence, _definition);
        before.ShouldEqual(EventStoreSubscriptionReadiness.Outcome.TimedOut);
        after.ShouldEqual(EventStoreSubscriptionReadiness.Outcome.Ready);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_not_return_ready_when_the_lifetime_changes_during_live_check(bool redact)
    {
        var (observer, history, readiness, installation) = SetUp();
        var sequence = history.Commit(_definition);
        await history.Store.Save(_definition);
        observer.GetSubscription().Returns(installation);
        observer.IsSubscriptionEstablished().Returns(_ =>
        {
            if (redact)
            {
                history.Redact(sequence);
            }
            else
            {
                history.Commit(_definition.Identifier, new EventStoreSubscriptionRemoved());
                history.Commit(_definition);
            }

            return true;
        });

        var outcome = await readiness.Wait(_definition.Identifier, TimeSpan.Zero, sequence, _definition);

        outcome.ShouldEqual(EventStoreSubscriptionReadiness.Outcome.Superseded);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_treat_unreadable_history_as_not_ready(bool canRetry)
    {
        var (observer, history, readiness, installation) = SetUp();
        var registration = new EventStoreSubscriptionAdded(_definition.SourceEventStore, _definition.EventTypes)
        {
            GenerationDelivery = _definition.GenerationDelivery
        };
        var sequence = history.Commit(_definition.Identifier, registration);
        await history.Store.Save(_definition);
        observer.GetSubscription().Returns(installation);
        observer.IsSubscriptionEstablished().Returns(true);
        history.Serializer.Deserialize(Arg.Any<AppendedEvent>()).Returns(_ => throw new InvalidOperationException(), _ => registration);

        var outcome = await readiness.Wait(_definition.Identifier, canRetry ? TimeSpan.FromSeconds(2) : TimeSpan.Zero, sequence, _definition);

        outcome.ShouldEqual(canRetry ? EventStoreSubscriptionReadiness.Outcome.Ready : EventStoreSubscriptionReadiness.Outcome.TimedOut);
    }

    (IObserver Observer, CommittedSubscriptionEvents History, EventStoreSubscriptionReadiness Readiness, ObserverSubscription Installation) SetUp()
    {
        var target = Substitute.For<IEventStoreStorage>();
        var history = new CommittedSubscriptionEvents(target, "target");
        var grains = Substitute.For<IGrainFactory>();
        var namespaces = Substitute.For<INamespaces>();
        namespaces.HasEveryNamespace().GetAll().Returns([EventStoreNamespaceName.Default]);
        grains.GetGrain<INamespaces>(Arg.Any<string>()).Returns(namespaces);
        var observer = Substitute.For<IObserver>();
        grains.GetGrain<IObserver>(Arg.Any<string>()).Returns(observer);
        var storage = Substitute.For<IStorage>();
        storage.GetEventStores().Returns(["target", "source"]);
        var readiness = new EventStoreSubscriptionReadiness(target, new(target, history.Serializer, null), new(grains, storage, "target"));
        var installation = ObserverSubscription.Unsubscribed with
        {
            ObserverId = new ObserverId("subscription->target"),
            EventTypes = [.. _definition.EventTypes],
            GenerationDelivery = _definition.GenerationDelivery,
            SubscriberType = typeof(IEventStoreSubscriptionObserverSubscriber),
            Arguments = "target"
        };
        return (observer, history, readiness, installation);
    }
}
