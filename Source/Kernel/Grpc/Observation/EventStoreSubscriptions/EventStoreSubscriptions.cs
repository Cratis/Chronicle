// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Grpc.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProtoBuf.Grpc;
using ConceptsEventStoreSubscriptionDefinition = Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition;
using ContractEventStoreSubscriptionDefinition = Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition;
using ContractIEventStoreSubscriptions = Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions.IEventStoreSubscriptions;

namespace Cratis.Chronicle.Services.Observation.EventStoreSubscriptions;

/// <summary>
/// Represents an implementation of <see cref="ContractIEventStoreSubscriptions"/>.
/// </summary>
/// <param name="grainFactory"><see cref="IGrainFactory"/> for creating grains.</param>
/// <param name="storage"><see cref="IStorage"/> for accessing subscription definitions.</param>
/// <param name="options"><see cref="IOptions{ChronicleOptions}"/> for configuration.</param>
/// <param name="httpContextAccessor">The current request accessor.</param>
/// <param name="proof">The kernel proof service that binds a subscription's creator to its registration.</param>
/// <param name="serializer">The serializer for the registration event.</param>
/// <param name="logger">The logger for reporting subscriptions that were not ready in time.</param>
internal sealed class EventStoreSubscriptions(
    IGrainFactory grainFactory,
    IStorage storage,
    IOptions<ChronicleOptions> options,
    IHttpContextAccessor? httpContextAccessor = null,
    IKernelEventProof? proof = null,
    IEventSerializer? serializer = null,
    ILogger<EventStoreSubscriptions>? logger = null) : ContractIEventStoreSubscriptions
{
    static readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new();

    /// <inheritdoc/>
    public async Task Add(AddEventStoreSubscriptions request, CallContext context = default)
    {
        EnsureNotReserved(request.TargetEventStore);
        foreach (var subscription in request.Subscriptions)
        {
            EnsureNotReserved(subscription.SourceEventStore);
            await SystemStoreGuard.Ensure(context, new(subscription.SourceEventStore), StoreAccess.Read, namespaceAddressed: false);
        }

        await SystemStoreGuard.Ensure(context, new(request.TargetEventStore), StoreAccess.Append | StoreAccess.Manage, namespaceAddressed: false);

        // Validate every pinned registration before reserving or appending any definition in this request.
        foreach (var subscription in request.Subscriptions.Where(_ => _.GenerationDelivery == Contracts.Observation.EventGenerationDelivery.Pinned))
        {
            var pins = subscription.EventTypes.Select(et => new EventType(et.Id, et.Generation)).ToArray();
            EventStoreSubscriptionGenerationValidation.ValidatePins(pins);
            foreach (var pin in pins.Distinct())
            {
                await EventStoreSubscriptionGenerationValidation.GetExactSchema(storage.GetEventStore(subscription.SourceEventStore).EventTypes, pin);
                await EventStoreSubscriptionGenerationValidation.GetExactSchema(storage.GetEventStore(request.TargetEventStore).EventTypes, pin);
            }
        }

        var eventSequence = grainFactory.GetSystemEventSequence(request.TargetEventStore);
        var subscriptionsManager = grainFactory.GetGrain<IEventStoreSubscriptionsManager>(request.TargetEventStore);
        var creator = ProvenCreator(context);

        foreach (var subscription in request.Subscriptions)
        {
            var definition = new ConceptsEventStoreSubscriptionDefinition(
                new EventStoreSubscriptionId(subscription.Identifier),
                new EventStoreName(subscription.SourceEventStore),
                subscription.EventTypes.Select(et => new EventType(et.Id, et.Generation)).ToArray())
            {
                GenerationDelivery = (EventGenerationDelivery)subscription.GenerationDelivery,
                NamedTags = (subscription.NamedTags ?? []).Select(_ => new NamedTag(new TagName(_.Name), _.Value)).ToArray(),
                Creator = creator is { } holder ? new EventStoreSubscriptionCreator(holder.Issuer, holder.Subject, holder.IsClient) : null
            };

            // Overlapping identical adds of one subscription take turns, so the later one judges committed state rather than a pending reservation.
            var gate = creator is null ? null : GateFor(request.TargetEventStore, subscription.Identifier);
            if (gate is not null)
            {
                await gate.WaitAsync();
            }

            try
            {
                var existingSubscriptions = await subscriptionsManager.GetSubscriptionDefinitions();
                var existing = existingSubscriptions.FirstOrDefault(s => s.Identifier == definition.Identifier);

                var needsRegistration = existing is null || !HasSameDefinition(existing, definition);
                if (!needsRegistration && creator is not null)
                {
                    // A reservation is not proof: an identical re-add is only a no-op when the committed registration proves this caller.
                    needsRegistration = await CommittedCreator(request.TargetEventStore, subscription.Identifier) != definition.Creator;
                }

                if (needsRegistration)
                {
                    await Register(request.TargetEventStore, definition, creator, eventSequence, subscriptionsManager);
                }
            }
            finally
            {
                gate?.Release();
            }

            // Existing matching definitions still need to be reactivated after reconnects and server restarts.
            // Without this, subscriptions can remain persisted but disconnected indefinitely.
            await subscriptionsManager.SourceEventStoreAdded(definition.SourceEventStore);

            // Wait for the subscription to be ready before returning to the client.
            // This ensures that events are not lost if the client immediately starts publishing.
            try
            {
                await subscriptionsManager.WaitUntilSubscribed(
                    new EventStoreSubscriptionId(subscription.Identifier),
                    TimeSpan.FromSeconds(options.Value.Observers.SubscriptionReadyTimeout));
            }
            catch (TimeoutException) when (definition.GenerationDelivery == EventGenerationDelivery.Compatibility)
            {
                // Warn but don't fail - the subscription may still activate asynchronously.
                // This prevents blocking the client indefinitely if there are issues.
                logger?.SubscriptionNotReady(request.TargetEventStore, subscription.Identifier, options.Value.Observers.SubscriptionReadyTimeout);
            }
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The removals are appended together rather than one at a time, so the order in which they land in the system
    /// event sequence relative to each other is no longer the order they appear in the request. Each removal targets
    /// its own event source - the subscription identifier - so per-stream ordering is unaffected, and observers
    /// partition by event source, so nothing observes the relative order of two different subscriptions being removed.
    /// </remarks>
    public async Task Remove(RemoveEventStoreSubscriptions request, CallContext context = default)
    {
        EnsureNotReserved(request.TargetEventStore);
        await SystemStoreGuard.Ensure(context, new(request.TargetEventStore), StoreAccess.Append | StoreAccess.Manage, namespaceAddressed: false);
        var eventSequence = grainFactory.GetSystemEventSequence(request.TargetEventStore);
        await Task.WhenAll(request.SubscriptionIds.Select(subscriptionId => eventSequence.Append(subscriptionId, new EventStoreSubscriptionRemoved())));
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ContractEventStoreSubscriptionDefinition>> GetSubscriptions(GetEventStoreSubscriptionsRequest request)
    {
        await SystemStoreGuard.EnsureNotSystemFromRequest(httpContextAccessor?.HttpContext, new(request.TargetEventStore), StoreAccess.Read);
        var definitions = await storage.GetEventStore(request.TargetEventStore).EventStoreSubscriptions.GetAll();
        return definitions.Select(definition => new ContractEventStoreSubscriptionDefinition
        {
            Identifier = definition.Identifier.Value,
            SourceEventStore = definition.SourceEventStore.Value,
            EventTypes = definition.EventTypes.Select(et => new Contracts.Events.EventType { Id = et.Id, Generation = et.Generation }).ToList(),
            GenerationDelivery = (Contracts.Observation.EventGenerationDelivery)definition.GenerationDelivery,
            NamedTags = definition.NamedTags.Select(tag => new Contracts.Events.NamedTag { Name = tag.Name.Value, Value = tag.Value }).ToList()
        });
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Uses the same readiness check as <see cref="Add"/>, so it reports what <see cref="Add"/> would have waited for, and needs the
    /// same access as <see cref="Add"/>: the check occupies the target store's subscriptions manager while it waits. The whole call
    /// waits at most the configured subscription ready timeout, however many subscriptions it names, so a caller cannot hold
    /// it longer than one <see cref="Add"/> can. A subscription not reached before the wait runs out is reported as not ready without being checked, so no grain call is made once the budget is spent.
    /// </remarks>
    public async Task<EventStoreSubscriptionsReadiness> WaitUntilReady(WaitForEventStoreSubscriptions request, CallContext context = default)
    {
        EnsureNotReserved(request.TargetEventStore);
        await SystemStoreGuard.Ensure(context, new(request.TargetEventStore), StoreAccess.Append | StoreAccess.Manage, namespaceAddressed: false);

        var cap = TimeSpan.FromSeconds(options.Value.Observers.SubscriptionReadyTimeout);
        var requested = TimeSpan.FromMilliseconds(Math.Max(0, request.TimeoutMilliseconds));
        var wait = Stopwatch.StartNew();
        var timeout = requested < cap ? requested : cap;
        var subscriptionsManager = grainFactory.GetGrain<IEventStoreSubscriptionsManager>(request.TargetEventStore);
        var readiness = new EventStoreSubscriptionsReadiness();

        foreach (var subscriptionId in request.SubscriptionIds.Distinct(StringComparer.Ordinal))
        {
            var remaining = timeout - wait.Elapsed;
            if (remaining <= TimeSpan.Zero)
            {
                readiness.NotReady.Add(subscriptionId);
                continue;
            }

            try
            {
                await subscriptionsManager.WaitUntilSubscribed(new EventStoreSubscriptionId(subscriptionId), remaining);
            }
            catch (TimeoutException)
            {
                readiness.NotReady.Add(subscriptionId);
            }
        }

        return readiness;
    }

    static SemaphoreSlim GateFor(string eventStore, string subscription) =>
        _gates.GetOrAdd($"{eventStore}/{subscription}", _ => new SemaphoreSlim(1, 1));

    static Identity CausedBy()
    {
        if (RequestContext.Get(WellKnownKeys.UserIdentity) is string subject && !string.IsNullOrWhiteSpace(subject))
        {
            var name = RequestContext.Get(WellKnownKeys.UserName) as string;
            var userName = RequestContext.Get(WellKnownKeys.UserPreferredUserName) as string;
            return new Identity(subject, string.IsNullOrWhiteSpace(name) ? subject : name, string.IsNullOrWhiteSpace(userName) ? subject : userName);
        }

        return Identity.System;
    }

    static void EnsureNotReserved(string eventStore)
    {
        if (string.Equals(eventStore, EventStoreName.System.Value, StringComparison.OrdinalIgnoreCase)
            || eventStore.AsSpan().IndexOf(KeyHelper.Separator) >= 0)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "The event store is reserved for the kernel."));
        }
    }

    static bool HasSameDefinition(ConceptsEventStoreSubscriptionDefinition existing, ConceptsEventStoreSubscriptionDefinition incoming)
    {
        if (existing.SourceEventStore != incoming.SourceEventStore || existing.GenerationDelivery != incoming.GenerationDelivery)
        {
            return false;
        }

        var existingEventTypes = existing.EventTypes.ToHashSet();
        var incomingEventTypes = incoming.EventTypes.ToHashSet();
        return existingEventTypes.SetEquals(incomingEventTypes) && existing.NamedTags.ToHashSet().SetEquals(incoming.NamedTags);
    }

    static EventStoreSubscriptionAdded ToAddedEvent(ConceptsEventStoreSubscriptionDefinition definition) =>
        new(definition.SourceEventStore, definition.EventTypes)
        {
            GenerationDelivery = definition.GenerationDelivery,
            NamedTags = definition.NamedTags.Select(_ => new EventStoreSubscriptionTag(_.Name.Value, _.Value)).ToArray()
        };

    /// <summary>
    /// Gets the authenticated caller as the creator, only while ownership is enforced and the caller can be identified.
    /// </summary>
    PrincipalKey? ProvenCreator(CallContext context)
    {
        if (!options.Value.Authentication.EnforceStoreEntitlements || proof is null || serializer is null) return null;
        var holder = PrincipalKey.From(SystemStoreGuard.HttpContextFor(context)?.User ?? httpContextAccessor?.HttpContext?.User, options.Value.Authentication);
        return holder.IsUnidentified || string.IsNullOrWhiteSpace(holder.Subject) ? null : holder;
    }

    async Task Register(
        string targetEventStore,
        ConceptsEventStoreSubscriptionDefinition definition,
        PrincipalKey? creator,
        IEventSequence eventSequence,
        IEventStoreSubscriptionsManager subscriptionsManager)
    {
        if (creator is not { } provenCreator)
        {
            await subscriptionsManager.Add(definition);
            await eventSequence.Append(definition.Identifier.Value, ToAddedEvent(definition));
            return;
        }

        var token = Guid.NewGuid();
        try
        {
            await subscriptionsManager.Reserve(definition, token);
            await AppendProven(targetEventStore, definition.Identifier.Value, ToAddedEvent(definition) with { Creator = provenCreator });
        }
        catch
        {
            await subscriptionsManager.ReleaseReservation(definition.Identifier, token);
            throw;
        }
    }

    Task<EventStoreSubscriptionCreator?> CommittedCreator(string targetEventStore, string subscription)
    {
        var sequence = storage.GetEventStore(targetEventStore).GetNamespace(EventStoreNamespaceName.Default).GetEventSequence(EventSequenceId.System);
        return EventStoreSubscriptionProvenance.CommittedCreator(proof!, serializer!, sequence, targetEventStore, EventStoreNamespaceName.Default, subscription);
    }

    async Task AppendProven(string targetEventStore, string subscription, EventStoreSubscriptionAdded added)
    {
        var @namespace = EventStoreNamespaceName.Default;
        var storageSequence = storage.GetEventStore(targetEventStore).GetNamespace(@namespace).GetEventSequence(EventSequenceId.System);
        var eventSequence = grainFactory.GetSystemEventSequence(targetEventStore);
        for (var attempt = 0; attempt < 8; attempt++)
        {
            // The scope binds the append to the committed predecessor, so a competing change forces a re-read and a fresh signature.
            var predecessor = await EventStoreSubscriptionProvenance.TailOf(storageSequence, subscription);
            var signed = EventStoreSubscriptionProvenance.Sign(proof!, targetEventStore, @namespace, subscription, predecessor, added);
            var type = typeof(EventStoreSubscriptionAdded).GetEventType();
            var @event = new EventToAppend(EventSourceType.Default, subscription, EventStreamType.All, EventStreamId.Default, type, [], serializer!.Serialize(signed));
            var scopes = new ConcurrencyScopes(new Dictionary<EventSourceId, ConcurrencyScope>
            {
                [subscription] = new(predecessor, EventSourceId: true, EventStreamType: null, EventStreamId: null, EventSourceType: null, EventTypes: EventStoreSubscriptionProvenance.ScopeTypes)
            });
            var result = await eventSequence.AppendMany([@event], CorrelationId.New(), [], CausedBy(), scopes);
            if (result.HasConcurrencyViolations) continue;
            if (!result.IsSuccess || !result.ConcurrencyCheckPerformed) throw new InvalidOperationException("The proven event store subscription could not be appended.");
            return;
        }

        throw new InvalidOperationException("The event store subscription changed repeatedly; retry the operation.");
    }
}
