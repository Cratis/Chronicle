// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Observation;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using ContractEventStoreSubscriptionDefinition = Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition;
using ContractEventType = Cratis.Chronicle.Contracts.Events.EventType;
using IEventTypes = Cratis.Chronicle.Events.IEventTypes;

namespace Cratis.Chronicle.EventStoreSubscriptions;

/// <summary>
/// Represents an implementation of <see cref="IEventStoreSubscriptions"/>.
/// </summary>
/// <param name="eventTypes">The <see cref="IEventTypes"/>.</param>
/// <param name="eventStore">The <see cref="IEventStore"/>.</param>
/// <param name="logger">The <see cref="ILogger"/>.</param>
public class EventStoreSubscriptions(IEventTypes eventTypes, IEventStore eventStore, ILogger<EventStoreSubscriptions> logger) : IEventStoreSubscriptions
{
    readonly IChronicleServicesAccessor _servicesAccessor = (eventStore.Connection as IChronicleServicesAccessor)!;

    /// <inheritdoc/>
    public async Task Subscribe(EventStoreSubscriptionId subscriptionId, string sourceEventStore, Action<IEventStoreSubscriptionBuilder>? configure = default)
    {
        var builder = new EventStoreSubscriptionBuilder(eventTypes, subscriptionId, sourceEventStore);
        configure?.Invoke(builder);
        var definition = builder.Build();
        var subscribedEventTypes = definition.GenerationDelivery == EventGenerationDelivery.Pinned
            ? definition.EventTypePins.Select(et => new ContractEventType { Id = et.Id.Value, Generation = et.Generation.Value }).ToList()
            : definition.EventTypes.Select(et => new ContractEventType { Id = et.Value, Generation = 1 }).ToList();

        // The kernel delivers nothing for an empty event type list; re-registering one keeps the previously listed event types.
        // Warn for now; the next major refuses such a subscription with EventStoreSubscriptionHasNoEventTypes.
        if (subscribedEventTypes.Count == 0)
        {
            logger.SubscribingWithoutEventTypes(subscriptionId, sourceEventStore);
        }

        logger.Subscribing(subscriptionId, sourceEventStore);

        var request = new AddEventStoreSubscriptions
        {
            TargetEventStore = eventStore.Name,
            Subscriptions =
            [
                new ContractEventStoreSubscriptionDefinition
                {
                    Identifier = definition.Id.Value,
                    SourceEventStore = definition.SourceEventStore,
                    EventTypes = subscribedEventTypes,
                    GenerationDelivery = (Contracts.Observation.EventGenerationDelivery)definition.GenerationDelivery,
                    NamedTags = definition.NamedTags.Select(tag => new Contracts.Events.NamedTag { Name = tag.Name.Value, Value = tag.Value }).ToList()
                }
            ]
        };

        await _servicesAccessor.Services.EventStoreSubscriptions.Add(request);
    }

    /// <inheritdoc/>
    public async Task Unsubscribe(EventStoreSubscriptionId subscriptionId)
    {
        logger.Unsubscribing(subscriptionId);

        var request = new RemoveEventStoreSubscriptions
        {
            TargetEventStore = eventStore.Name,
            SubscriptionIds = [subscriptionId.Value]
        };

        await _servicesAccessor.Services.EventStoreSubscriptions.Remove(request);
    }

    /// <inheritdoc/>
    public async Task<EventStoreSubscriptionReadiness> WaitUntilReady(EventStoreSubscriptionId subscriptionId, TimeSpan timeout)
    {
        var request = new WaitForEventStoreSubscriptions
        {
            TargetEventStore = eventStore.Name,
            SubscriptionIds = [subscriptionId.Value],
            TimeoutMilliseconds = (int)Math.Clamp(timeout.TotalMilliseconds, 0, int.MaxValue)
        };

        try
        {
            var readiness = await _servicesAccessor.Services.EventStoreSubscriptions.WaitUntilReady(request);
            return readiness.NotReady.Contains(subscriptionId.Value) ? EventStoreSubscriptionReadiness.NotReady : EventStoreSubscriptionReadiness.Ready;
        }
        catch (RpcException exception) when (exception.StatusCode == StatusCode.Unimplemented)
        {
            return EventStoreSubscriptionReadiness.Unknown;
        }
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<EventStoreSubscriptionDefinition>> GetAll()
    {
        var request = new GetEventStoreSubscriptionsRequest { TargetEventStore = eventStore.Name };
        var subscriptions = await _servicesAccessor.Services.EventStoreSubscriptions.GetSubscriptions(request);

        return subscriptions.Select(s => new EventStoreSubscriptionDefinition(
            new EventStoreSubscriptionId(s.Identifier),
            s.SourceEventStore,
            s.EventTypes.Select(et => new Events.EventTypeId(et.Id)))
        {
            GenerationDelivery = (EventGenerationDelivery)s.GenerationDelivery,
            EventTypePins = s.EventTypes.Select(et => new Events.EventType(et.Id, et.Generation)).ToArray(),
            NamedTags = (s.NamedTags ?? []).Select(tag => new NamedTag(new TagName(tag.Name), tag.Value)).ToArray()
        });
    }
}
