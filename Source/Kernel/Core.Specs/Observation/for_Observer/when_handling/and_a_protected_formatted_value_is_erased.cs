// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Observation.Webhooks;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager;
using Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager.given;
using Orleans.TestKit;
using WebhookEvents = Cratis.Chronicle.Concepts.Observation.Webhooks.EventsToObserve;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_a_protected_formatted_value_is_erased : given.an_observer_with_subscription_for_specific_event_type
{
    readonly ClientReleaseFixture _fixture = new(CreateSchema());

    protected override IEventCompliance CreateEventCompliance() => _fixture.Compliance;

    [Theory]
    [InlineData(typeof(IReducerObserverSubscriber))]
    [InlineData(typeof(IReactorObserverSubscriber))]
    [InlineData(typeof(IWebhookObserverSubscriber))]
    [InlineData(typeof(IProjectionObserverSubscriber))]
    [InlineData(typeof(IEventStoreSubscriptionObserverSubscriber))]
    async Task should_only_change_external_delivery(Type subscriberType)
    {
        var reactor = Substitute.For<IReactorObserverSubscriber>();
        var reducer = Substitute.For<IReducerObserverSubscriber>();
        var webhook = Substitute.For<IWebhookObserverSubscriber>();
        var projection = Substitute.For<IProjectionObserverSubscriber>();
        var subscriptionForwarder = Substitute.For<IEventStoreSubscriptionObserverSubscriber>();
        _silo.AddProbe<IEventStoreSubscriptionObserverSubscriber>(_ => subscriptionForwarder);
        _silo.AddProbe<IReactorObserverSubscriber>(_ => reactor);
        _silo.AddProbe<IReducerObserverSubscriber>(_ => reducer);
        _silo.AddProbe<IWebhookObserverSubscriber>(_ => webhook);
        _silo.AddProbe<IProjectionObserverSubscriber>(_ => projection);
        var subscribers = new Dictionary<Type, IObserverSubscriber>
        {
            [typeof(IReactorObserverSubscriber)] = reactor,
            [typeof(IReducerObserverSubscriber)] = reducer,
            [typeof(IWebhookObserverSubscriber)] = webhook,
            [typeof(IProjectionObserverSubscriber)] = projection,
            [typeof(IEventStoreSubscriptionObserverSubscriber)] = subscriptionForwarder
        };
        var subscriber = subscribers[subscriberType];
        _subscriber = subscriber;
        AppendedEvent? delivered = null;
        ObserverSubscriberResult Receive(IEnumerable<AppendedEvent> events)
        {
            delivered = events.Single();
            return ObserverSubscriberResult.Ok(42UL);
        }

        subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => Receive(call.Arg<IEnumerable<AppendedEvent>>()));
        webhook.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>(), Arg.Any<CancellationToken>())
            .Returns(call => Receive(call.Arg<IEnumerable<AppendedEvent>>()));
        var registration = _fixture.Registration with { Type = event_type };
        _eventTypesStorage.GetFor(Arg.Any<IEnumerable<EventType>>()).Returns([registration]);
        _eventTypesStorage.GetDefinition(event_type.Id).Returns(new EventTypeDefinition(event_type.Id, EventTypeOwner.Client, false, [new(event_type.Generation, registration.Schema)], []));
        _observer.SetSubscription(subscription with { SubscriberType = subscriberType });
        var stored = await _fixture.Store(new() { ["id"] = Guid.NewGuid(), ["date"] = "2025-02-03" }, "erased", 42, erased: true);

        await _observer.Handle("partition", [stored with { Context = stored.Context with { EventType = event_type } }]);

        delivered.ShouldNotBeNull();
        using var client = when_releasing_values_for_the_client.CreateClient();
        var options = client.Options.JsonSerializerOptions;
        var payload = subscriberType == typeof(IWebhookObserverSubscriber)
            ? JsonSerializer.SerializeToElement(new WebhookEvents("partition", [delivered!]), options).GetProperty("events")[0].GetProperty("content")
            : JsonSerializer.SerializeToElement(delivered!.Content, options);
        if (subscriberType == typeof(IProjectionObserverSubscriber) || subscriberType == typeof(IEventStoreSubscriptionObserverSubscriber))
        {
            payload.GetProperty("id").GetString().ShouldEqual(string.Empty);
            payload.GetProperty("date").GetString().ShouldEqual(string.Empty);
        }
        else
        {
            var converted = payload.Deserialize<Registered>(options)!;
            converted.Id.ShouldEqual(Guid.Empty);
            converted.Date.ShouldEqual(DateOnly.MinValue);
        }
    }

    static JsonSchema CreateSchema()
    {
        var schema = when_releasing_values_for_the_client.SchemaFor(typeof(Registered));
        when_releasing_values_for_the_client.Mark(schema.Properties["id"]);
        when_releasing_values_for_the_client.Mark(schema.Properties["date"]);
        return schema;
    }

    public record Registered(Guid Id, DateOnly Date);
}
