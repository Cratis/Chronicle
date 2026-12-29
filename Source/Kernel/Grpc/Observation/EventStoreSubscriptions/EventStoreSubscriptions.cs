// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Releases;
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
using WithdrawalDecision = Cratis.Chronicle.Observation.EventStoreSubscriptions.EventStoreSubscriptionWithdrawal;

namespace Cratis.Chronicle.Services.Observation.EventStoreSubscriptions;

/// <summary>
/// Represents an implementation of <see cref="ContractIEventStoreSubscriptions"/>.
/// </summary>
/// <param name="grainFactory"><see cref="IGrainFactory"/> for creating grains.</param>
/// <param name="storage"><see cref="IStorage"/> for accessing subscription definitions.</param>
/// <param name="options"><see cref="IOptions{ChronicleOptions}"/> for configuration.</param>
/// <param name="serializer">The serializer that reads the committed subscription history and writes the registration event.</param>
/// <param name="eventTypes">The kernel event types, registered in the target store before a new subscription is appended to it.</param>
/// <param name="httpContextAccessor">The current request accessor.</param>
/// <param name="proof">The kernel proof service that binds a subscription's creator to its registration.</param>
/// <param name="logger">The logger for reporting subscriptions that were not ready in time.</param>
/// <param name="clusterReleases">The releases of the silos serving subscriptions.</param>
internal sealed partial class EventStoreSubscriptions(
    IGrainFactory grainFactory,
    IStorage storage,
    IOptions<ChronicleOptions> options,
    IEventSerializer serializer,
    IEventTypes eventTypes,
    IHttpContextAccessor? httpContextAccessor = null,
    IKernelEventProof? proof = null,
    ILogger<EventStoreSubscriptions>? logger = null,
    IClusterReleases? clusterReleases = null) : ContractIEventStoreSubscriptions
{
    static readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new();

    /// <inheritdoc/>
    public async Task Add(AddEventStoreSubscriptions request, CallContext context = default) =>
        await RegisterBatch(request, context, withRevisions: false);

    /// <inheritdoc/>
    public Task<AddedEventStoreSubscriptions> AddWithRevisions(AddEventStoreSubscriptions request, CallContext context = default) =>
        RegisterBatch(request, context, withRevisions: true);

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
        var subscriptionsManager = grainFactory.GetGrain<IEventStoreSubscriptionsManager>(request.TargetEventStore);
        await Task.WhenAll(request.SubscriptionIds.Select(async subscriptionId =>
        {
            var result = await eventSequence.Append(subscriptionId, new EventStoreSubscriptionRemoved());
            if (!result.IsSuccess)
            {
                throw Refused(request.TargetEventStore, subscriptionId, result.GetRefusalCodes(), result.Errors);
            }

            await subscriptionsManager.Remove(new EventStoreSubscriptionId(subscriptionId));
        }));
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
    /// Uses the same readiness check and access as <see cref="Add"/>, without occupying the target store's subscriptions manager.
    /// A subscription not reached before the configured wait budget runs out is reported as not ready without being checked.
    /// </remarks>
    public async Task<EventStoreSubscriptionsReadiness> WaitUntilReady(WaitForEventStoreSubscriptions request, CallContext context = default)
    {
        EnsureNotReserved(request.TargetEventStore);
        await SystemStoreGuard.Ensure(context, new(request.TargetEventStore), StoreAccess.Append | StoreAccess.Manage, namespaceAddressed: false);

        var cap = TimeSpan.FromSeconds(options.Value.Observers.SubscriptionReadyTimeout);
        var requested = TimeSpan.FromMilliseconds(Math.Max(0, request.TimeoutMilliseconds));
        var wait = Stopwatch.StartNew();
        var timeout = requested < cap ? requested : cap;
        var target = storage.GetEventStore(request.TargetEventStore);
        var check = ReadinessFor(request.TargetEventStore, target, HistoryFor(target));
        var readiness = new EventStoreSubscriptionsReadiness();

        foreach (var subscriptionId in request.SubscriptionIds.Distinct(StringComparer.Ordinal))
        {
            var remaining = timeout - wait.Elapsed;
            if (remaining <= TimeSpan.Zero)
            {
                readiness.NotReady.Add(subscriptionId);
                continue;
            }

            if (await check.Wait(new EventStoreSubscriptionId(subscriptionId), remaining) != EventStoreSubscriptionReadiness.Outcome.Ready)
            {
                readiness.NotReady.Add(subscriptionId);
            }
        }

        return readiness;
    }

    static ConceptsEventStoreSubscriptionDefinition ToDefinition(ContractEventStoreSubscriptionDefinition subscription, PrincipalKey? creator) =>
        new(
            new EventStoreSubscriptionId(subscription.Identifier),
            new EventStoreName(subscription.SourceEventStore),
            subscription.EventTypes.Select(et => new EventType(et.Id, et.Generation)).ToArray())
        {
            GenerationDelivery = (EventGenerationDelivery)subscription.GenerationDelivery,
            NamedTags = (subscription.NamedTags ?? []).Select(_ => new NamedTag(new TagName(_.Name), _.Value)).ToArray(),
            Creator = creator is { } holder ? new EventStoreSubscriptionCreator(holder.Issuer, holder.Subject, holder.IsClient) : null
        };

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

    static EventStoreSubscriptionAdded ToAddedEvent(ConceptsEventStoreSubscriptionDefinition definition) =>
        new(definition.SourceEventStore, definition.EventTypes)
        {
            GenerationDelivery = definition.GenerationDelivery,
            NamedTags = definition.NamedTags.Select(_ => new EventStoreSubscriptionTag(_.Name.Value, _.Value)).ToArray()
        };

    async Task<AddedEventStoreSubscriptions> RegisterBatch(AddEventStoreSubscriptions request, CallContext context, bool withRevisions)
    {
        await ValidateRegistration(request, context);
        var target = request.TargetEventStore;
        var eventSequence = grainFactory.GetSystemEventSequence(target);
        var manager = grainFactory.GetGrain<IEventStoreSubscriptionsManager>(target);
        var creator = ProvenCreator(context);
        var targetStorage = storage.GetEventStore(target);
        var history = HistoryFor(targetStorage);
        var readiness = ReadinessFor(target, targetStorage, history);
        var destination = new RegistrationTarget(target, eventSequence, manager, history, new(() => eventTypes.DiscoverAndRegister(target)));
        var response = new AddedEventStoreSubscriptions();

        foreach (var subscription in request.Subscriptions)
        {
            if ((subscription.EventTypes?.Count ?? 0) == 0)
            {
                logger?.SubscriptionWithoutEventTypes(target, subscription.Identifier, subscription.SourceEventStore);
            }

            var definition = ToDefinition(subscription, creator);
            var (sequence, revision) = await Register(destination, definition, creator, withRevisions);
            await Reconcile(target, definition.Identifier, manager, definition);
            var timeout = TimeSpan.FromSeconds(options.Value.Observers.SubscriptionReadyTimeout);
            var outcome = await readiness.Wait(definition.Identifier, timeout, sequence, definition);
            ReportReadiness(target, definition, (outcome, timeout), withRevisions);
            if (withRevisions)
            {
                response.Subscriptions.Add(new()
                {
                    Identifier = subscription.Identifier,
                    Revision = revision,
                    Ready = outcome == EventStoreSubscriptionReadiness.Outcome.Ready
                });
            }
        }

        return response;
    }

    async Task ValidateRegistration(AddEventStoreSubscriptions request, CallContext context)
    {
        EnsureNotReserved(request.TargetEventStore);
        foreach (var subscription in request.Subscriptions)
        {
            EnsureNotReserved(subscription.SourceEventStore);
            await SystemStoreGuard.Ensure(context, new(subscription.SourceEventStore), StoreAccess.Read, namespaceAddressed: false);
        }

        await SystemStoreGuard.Ensure(context, new(request.TargetEventStore), StoreAccess.Append | StoreAccess.Manage, namespaceAddressed: false);

        // Validate every pinned registration before appending any definition in this request.
        foreach (var subscription in request.Subscriptions.Where(_ => _.GenerationDelivery == Contracts.Observation.EventGenerationDelivery.Pinned))
        {
            var pins = subscription.EventTypes.Select(et => new EventType(et.Id, et.Generation)).ToArray();
            EventStoreSubscriptionGenerationValidation.ValidatePins(pins);

            // Getting a store registers it, so a source that does not exist yet is refused before it is looked up.
            var source = await storage.GetRegisteredSource(new EventStoreSubscriptionId(subscription.Identifier), subscription.SourceEventStore, pins[0]);

            foreach (var pin in pins.Distinct())
            {
                await EventStoreSubscriptionGenerationValidation.GetExactSchema(storage.GetEventStore(source).EventTypes, pin);
                await EventStoreSubscriptionGenerationValidation.GetExactSchema(storage.GetEventStore(request.TargetEventStore).EventTypes, pin);
            }
        }
    }

    async Task<(EventSequenceNumber Sequence, EventStoreSubscriptionRevision? Revision)> Register(
        RegistrationTarget target,
        ConceptsEventStoreSubscriptionDefinition definition,
        PrincipalKey? creator,
        bool withRevisions)
    {
        // Proven registrations of the same subscription take turns before deciding whether to append.
        var gate = creator is null ? null : GateFor(target.Name, definition.Identifier.Value);
        if (gate is not null) await gate.WaitAsync();
        try
        {
            return await AppendOrTouch(target, definition, creator, withRevisions);
        }
        finally
        {
            gate?.Release();
        }
    }

    async Task<(EventSequenceNumber Sequence, EventStoreSubscriptionRevision? Revision)> AppendOrTouch(
        RegistrationTarget target,
        ConceptsEventStoreSubscriptionDefinition definition,
        PrincipalKey? creator,
        bool withRevisions)
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var (tail, lifecycle) = await target.History.Read(definition.Identifier);
            var legacy = (lifecycle as EventStoreSubscriptionLifecycle.Live)?.LegacyDefinition;
            var covered = EventStoreSubscriptionCoverage.Covers(legacy, definition) &&
                (creator is null || legacy?.Creator == definition.Creator);
            if (!covered) return await CommitRegistration(target, definition, creator, withRevisions);
            if (await target.Manager.TryTouch(definition.Identifier, tail)) return (tail, null);
        }

        throw new InvalidOperationException("The event store subscription changed repeatedly; retry the operation.");
    }

    async Task<(EventSequenceNumber Sequence, EventStoreSubscriptionRevision? Revision)> CommitRegistration(
        RegistrationTarget target, ConceptsEventStoreSubscriptionDefinition definition, PrincipalKey? creator, bool withRevisions)
    {
        // Capture the touch before appending so a covered registration after our commit cannot be absorbed into the token.
        var touch = withRevisions ? await target.Manager.GetTouch(definition.Identifier) : default;

        // The target store may not exist until this registration. A subscription that is already covered never gets here.
        await target.EventTypesRegistration.Value;
        var sequence = await AppendRegistration(target.Name, definition, creator, target.Sequence);
        var revision = withRevisions ? await ReadRevisionAt(target.History, definition.Identifier, sequence, touch) : null;
        return (sequence, revision);
    }

    EventStoreSubscriptionAppendRefused Refused(string target, string subscription, string codes, IEnumerable<AppendError> errors)
    {
        logger?.SubscriptionAppendRefused(target, subscription, codes, string.Join("; ", errors.Select(error => error.Value)));
        return new(subscription, codes);
    }

    void ReportReadiness(
        string target,
        ConceptsEventStoreSubscriptionDefinition definition,
        (EventStoreSubscriptionReadiness.Outcome Outcome, TimeSpan Timeout) readiness,
        bool withRevisions)
    {
        var throwIfNotReady = !withRevisions && definition.GenerationDelivery == EventGenerationDelivery.Pinned;
        switch (readiness.Outcome)
        {
            case EventStoreSubscriptionReadiness.Outcome.Superseded when throwIfNotReady:
                throw new RpcException(new Status(StatusCode.Aborted, $"Subscription '{definition.Identifier}' was superseded before becoming ready."));
            case EventStoreSubscriptionReadiness.Outcome.TimedOut when throwIfNotReady:
                throw new TimeoutException($"Subscription '{definition.Identifier}' did not become ready within {readiness.Timeout.TotalMilliseconds}ms");
            case EventStoreSubscriptionReadiness.Outcome.Superseded:
                logger?.SubscriptionSuperseded(target, definition.Identifier.Value);
                break;
            case EventStoreSubscriptionReadiness.Outcome.TimedOut:
                logger?.SubscriptionNotReady(target, definition.Identifier.Value, options.Value.Observers.SubscriptionReadyTimeout);
                break;
        }
    }

    async Task Reconcile(string target, EventStoreSubscriptionId id, IEventStoreSubscriptionsManager manager, ConceptsEventStoreSubscriptionDefinition? definition)
    {
        try
        {
            if (definition is null)
            {
                await manager.Remove(id);
                return;
            }

            // Reconcile this registration even on reconnect; a source-wide refresh would repeat work for the whole batch.
            await manager.Add(definition);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The committed log is the acknowledgement. Reconciliation can catch up separately.
            logger?.SubscriptionReconcileFailed(ex, target, id.Value);
        }
    }

    /// <summary>
    /// Gets the authenticated caller as the creator, only while ownership is enforced and the caller can be identified.
    /// </summary>
    PrincipalKey? ProvenCreator(CallContext context) =>
        options.Value.Authentication.EnforceStoreEntitlements && proof is not null ? IdentifiedCaller(context) : null;

    PrincipalKey? IdentifiedCaller(CallContext context)
    {
        var holder = PrincipalKey.From(SystemStoreGuard.HttpContextFor(context)?.User ?? httpContextAccessor?.HttpContext?.User, options.Value.Authentication);
        return holder.IsUnidentified || string.IsNullOrWhiteSpace(holder.Subject) ? null : holder;
    }

    EventStoreSubscriptionHistory HistoryFor(IEventStoreStorage target) =>
        new(target, serializer, options.Value.Authentication.EnforceStoreEntitlements ? proof : null);

    EventStoreSubscriptionReadiness ReadinessFor(EventStoreName targetName, IEventStoreStorage target, EventStoreSubscriptionHistory history) =>
        new(target, history, new EventStoreSubscriptionObservers(grainFactory, storage, targetName), EventStoreSubscriptionsFloor.IsReached(clusterReleases));

    async Task<EventSequenceNumber> AppendRegistration(
        string targetEventStore,
        ConceptsEventStoreSubscriptionDefinition definition,
        PrincipalKey? creator,
        IEventSequence eventSequence)
    {
        if (creator is { } provenCreator)
        {
            return await AppendProven(targetEventStore, definition.Identifier.Value, ToAddedEvent(definition) with { Creator = provenCreator });
        }

        var result = await eventSequence.Append(definition.Identifier.Value, ToAddedEvent(definition));
        return result.IsSuccess && result.SequenceNumber.IsActualValue
            ? result.SequenceNumber
            : throw Refused(targetEventStore, definition.Identifier.Value, result.GetRefusalCodes(), result.Errors);
    }

    async Task<EventSequenceNumber> AppendProven(string targetEventStore, string subscription, EventStoreSubscriptionAdded added)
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
            var @event = new EventToAppend(EventSourceType.Default, subscription, EventStreamType.All, EventStreamId.Default, type, [], serializer.Serialize(signed));
            var result = await eventSequence.AppendMany([@event], CorrelationId.New(), [], CausedBy(), WithdrawalDecision.ScopeFor(subscription, predecessor));
            if (result.HasConcurrencyViolations) continue;
            if (!result.IsSuccess || !result.ConcurrencyCheckPerformed) throw Refused(targetEventStore, subscription, result.GetRefusalCodes(), result.Errors);
            return result.SequenceNumbers.Single();
        }

        throw new InvalidOperationException("The event store subscription changed repeatedly; retry the operation.");
    }

    sealed record RegistrationTarget(string Name, IEventSequence Sequence, IEventStoreSubscriptionsManager Manager, EventStoreSubscriptionHistory History, Lazy<Task> EventTypesRegistration);
}
