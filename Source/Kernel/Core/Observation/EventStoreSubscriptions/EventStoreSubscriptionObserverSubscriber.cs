// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Represents an implementation of <see cref="IEventStoreSubscriptionObserverSubscriber"/>.
/// </summary>
/// <param name="grainFactory"><see cref="IGrainFactory"/> for accessing event sequence grains.</param>
/// <param name="encryptionKeyStorage"><see cref="IEncryptionKeyStorage"/> for key propagation between event stores.</param>
/// <param name="jsonSerializerOptions"><see cref="JsonSerializerOptions"/> for serializing event content.</param>
/// <param name="logger">The logger.</param>
/// <param name="storage">Storage for current subscriptions and exact event generations.</param>
/// <param name="generationRelease">The pinned generation release boundary.</param>
/// <param name="namespaceCasing">The namespace casing resolver.</param>
public class EventStoreSubscriptionObserverSubscriber(
    IGrainFactory grainFactory,
    IEncryptionKeyStorage encryptionKeyStorage,
    JsonSerializerOptions jsonSerializerOptions,
    ILogger<EventStoreSubscriptionObserverSubscriber> logger,
    IStorage storage,
    IEventGenerationRelease generationRelease,
    INamespaceCasing namespaceCasing) : Grain, IEventStoreSubscriptionObserverSubscriber
{
    const string ForwardKeyPrefix = "event-store-subscription:";

    /// <summary>
    /// The tail through which the history held no live registration of a subscription for the source of this observer. Only a new
    /// lifecycle event changes that, and it moves the tail, so an unchanged tail makes reading the history again unnecessary.
    /// Changing an earlier event in place does not, for any history the kernel writes: a redacted registration blocks the
    /// subscription instead of bringing back an earlier one, and <see cref="Sequences.SystemSequenceAppendRules"/> refuses revisions
    /// of these events. Redaction could only make this source live if a contribution for it followed a live registration for
    /// another source, which <see cref="EventStoreSubscriptionContributionCompatibility"/> refuses.
    /// </summary>
    readonly Dictionary<(EventStoreName Target, EventStoreSubscriptionId Id), EventSequenceNumber> _notRegisteredThrough = [];

    /// <summary>
    /// The live registrations that name the source of this observer in another casing. Unlike an entry in
    /// <see cref="_notRegisteredThrough"/>, one can become invalid after a redaction at the same tail, so the mutation epoch counts too.
    /// </summary>
    readonly Dictionary<(EventStoreName Target, EventStoreSubscriptionId Id), (EventSequenceNumber Tail, EventSequenceMutationEpoch Epoch, EventStoreSubscriptionDefinition Definition)> _otherCasingThrough = [];

    ObserverKey _key = ObserverKey.NotSet;

    /// <inheritdoc/>
    public override Task OnActivateAsync(CancellationToken cancellationToken)
    {
        (_key, _) = this.GetKeys();
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task<ObserverSubscriberResult> OnNext(Key partition, IEnumerable<AppendedEvent> events, ObserverSubscriberContext context)
    {
        if (context.Metadata is not string targetEventStoreValue || string.IsNullOrEmpty(targetEventStoreValue))
        {
            logger.MissingTargetEventStore(_key);
            return new ObserverSubscriberResult(
                ObserverSubscriberState.Failed,
                EventSequenceNumber.Unavailable,
                ["Missing target event store in subscriber context"],
                string.Empty);
        }

        var targetEventStore = new EventStoreName(targetEventStoreValue);
        var targetNamespace = await namespaceCasing.Canonicalize(targetEventStore, _key.Namespace);
        var inboxSequenceId = new EventSequenceId($"{EventSequenceId.InboxPrefix}{_key.EventStore}");
        var inboxSequence = grainFactory.GetEventSequence(inboxSequenceId, targetEventStore, targetNamespace);

        var generation = new EventStoreSubscriptionTargetGeneration(storage.GetEventStore(_key.EventStore).EventTypes, storage.GetEventStore(targetEventStore).EventTypes, generationRelease, _key.EventStore, targetEventStore, storage.GetEventStore(_key.EventStore).GetNamespace(_key.Namespace).GetEventSequence(_key.EventSequenceId));
        var state = new ForwardingState(_key, inboxSequence, targetEventStore, targetNamespace, generation) { ReplayEpoch = context.ReplayEpoch };
        try
        {
            var definition = await ResolveDefinition(targetEventStore);
            if (definition is not null && definition.SourceEventStore != _key.EventStore)
            {
                // The subscription writes the source in another casing. Its inbox and keys follow the written name, as they do for an
                // observer subscribed under it, so an event delivered by both is still one event in the inbox.
                state.DeliveryKey = _key with { EventStore = definition.SourceEventStore };
                inboxSequenceId = new EventSequenceId($"{EventSequenceId.InboxPrefix}{definition.SourceEventStore}");
                state.InboxSequence = grainFactory.GetEventSequence(inboxSequenceId, targetEventStore, targetNamespace);
            }

            (var subscribedTypes, state.Pins) = BuildDeliveryPolicy(definition);
            var group = new ForwardGroup();
            foreach (var incoming in events)
            {
                if (!IsForSubscription(definition, subscribedTypes, incoming))
                {
                    // Never copied into the target inbox, but processed so the observer moves past it.
                    group.Entries.Add(new(incoming, null));
                    continue;
                }

                PreparedForward prepared;
                try
                {
                    prepared = await Prepare(incoming, state);
                }
                catch
                {
                    // The events before this one still forward and are acknowledged, as when each was appended on its own.
                    if (await FlushGroup(group, state, inboxSequenceId) is { } earlier)
                    {
                        return earlier;
                    }

                    throw;
                }

                if (!group.Shares(prepared.Event) && await FlushGroup(group, state, inboxSequenceId) is { } failure)
                {
                    return failure;
                }

                group.Entries.Add(new(incoming, prepared));
            }

            if (await FlushGroup(group, state, inboxSequenceId) is { } lastFailure)
            {
                return lastFailure;
            }

            logger.SuccessfullyForwardedEvents(_key, targetEventStore, inboxSequenceId);
            return ObserverSubscriberResult.Ok(state.LastForwarded);
        }
        catch (EventStoreSubscriptionGenerationUnavailable ex)
        {
            logger.ErrorForwardingEvents(ex, _key, targetEventStore, inboxSequenceId);
            return ObserverSubscriberResult.Failed(state.LastForwarded, ex.Message) with { FailurePolicy = WebhookDeliveryFailurePolicy.ParkPartition };
        }
        catch (Exception ex)
        {
            logger.ErrorForwardingEvents(ex, _key, targetEventStore, inboxSequenceId);
            return new ObserverSubscriberResult(
                ObserverSubscriberState.Failed,
                state.LastForwarded,
                [ex.Message],
                ex.StackTrace ?? string.Empty);
        }
    }

    static (HashSet<EventTypeId> SubscribedTypes, Dictionary<EventTypeId, EventType> Pins) BuildDeliveryPolicy(EventStoreSubscriptionDefinition? definition) =>
        (definition?.EventTypes.Select(type => type.Id).ToHashSet() ?? [],
         definition?.GenerationDelivery == EventGenerationDelivery.Pinned ? definition.EventTypes.Distinct().ToDictionary(type => type.Id) : []);

    static string DescribeFailureKind(AppendResult appendResult) => appendResult switch
    {
        { HasConstraintViolations: true } => "constraint violation",
        { HasConcurrencyViolations: true } => "concurrency violation",
        { HasErrors: true } => "append error",
        _ => "unknown append failure"
    };

    static IdempotencyKey ForwardKey(ObserverKey observer, AppendedEvent incoming, ReplayEpoch? replayEpoch)
    {
        // An unambiguous encoding of the delivery's identity, hashed so it always fits the key length and cannot be
        // composed by a caller. The source event's own occurrence time and correlation, fixed when it was appended, tell a
        // recreated source history apart from the one the inbox already holds. A replay forwards the history again, so
        // each replay operation has its own keys.
        var identity = JsonSerializer.Serialize(new[]
        {
            observer.ObserverId.Value,
            observer.EventStore.Value,
            observer.Namespace.Value,
            observer.EventSequenceId.Value,
            incoming.Context.SequenceNumber.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
            incoming.Context.Occurred.UtcTicks.ToString(System.Globalization.CultureInfo.InvariantCulture),
            incoming.Context.CorrelationId.Value.ToString("N"),
            replayEpoch?.Value.ToString("N") ?? string.Empty
        });
        return new($"{ForwardKeyPrefix}{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(identity)))}");
    }

    static EventToAppend ToAppend(AppendedEvent @event, JsonObject content) =>
        new(
            @event.Context.EventSourceType,
            @event.Context.EventSourceId,
            @event.Context.EventStreamType,
            @event.Context.EventStreamId,
            @event.Context.EventType,
            @event.Context.Tags,
            content,
            @event.Context.Occurred,
            @event.Context.Subject)
        {
            NamedTags = @event.Context.NamedTags.ToArray()
        };

    async Task<PreparedForward> Prepare(AppendedEvent incoming, ForwardingState state, Dictionary<EventTypeId, EventType>? pins = null)
    {
        var @event = await state.Generation.Release(incoming, pins ?? state.Pins);
        if (state.CopiedSubjects.Add(@event.Context.Subject))
        {
            await CopyEncryptionKeyIfMissingForTargetStore(@event.Context.Subject, state.TargetEventStore, state.TargetNamespace);
        }

        var content = await MapToTargetSchema(SerializeContent(@event.Content), @event.Context.EventType, state.TargetSchemas, state.TargetEventStore);
        return new(@event, content);
    }

    async Task<ObserverSubscriberResult?> FlushGroup(ForwardGroup group, ForwardingState state, EventSequenceId inboxSequenceId)
    {
        var entries = group.Entries.ToArray();
        group.Entries.Clear();
        var forwarded = entries.Where(entry => entry.Prepared is not null).ToArray();
        if (forwarded.Length >= 2 && await TryAppendBatch(forwarded, state))
        {
            state.LastForwarded = entries[^1].Incoming.Context.SequenceNumber;
            return null;
        }

        // A single event, or a batch that did not settle as a whole (a conflict, a violation or an error): forward one at a
        // time. The keys make this safe after a partial batch, and it is what tells the observer exactly which prefix landed.
        foreach (var entry in entries)
        {
            if (entry.Prepared is null)
            {
                state.LastForwarded = entry.Incoming.Context.SequenceNumber;
                continue;
            }

            var (@event, appendResult) = await ForwardEvent(entry.Incoming, state, null, entry.Prepared);
            if (!appendResult.IsSuccess)
            {
                return FailAppend(state, @event, appendResult, inboxSequenceId);
            }

            state.LastForwarded = @event.Context.SequenceNumber;
        }

        return null;
    }

    async Task<bool> TryAppendBatch(IReadOnlyList<ForwardEntry> forwarded, ForwardingState state)
    {
        // Events sharing correlation and causation append as one idempotent batch with the same per-event keys. Only a
        // whole-batch success is taken here; anything else is settled event by event by the caller.
        var first = forwarded[0].Prepared!.Event.Context;
        try
        {
            var result = await state.InboxSequence.AppendForwardedBatchFromSubscription(
                forwarded.Select(entry => ToAppend(entry.Prepared!.Event, entry.Prepared.Content)).ToArray(),
                forwarded.Select(entry => ForwardKey(state.DeliveryKey, entry.Incoming, state.ReplayEpoch)).ToArray(),
                first.CorrelationId,
                first.Causation,
                first.CausedBy);
            return result.IsSuccess && !result.Conflicts.Any();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.BatchForwardingFellBackToSingleAppends(ex, _key);

            // A call the receiving silo cannot take (a mixed-version cluster during a rolling upgrade) must never stall
            // forwarding: the serial path uses the same keys, so it settles whatever the failed batch may have written.
            return false;
        }
    }

    async Task<IdempotentAppendResult> AppendToInbox(ForwardingState state, AppendedEvent incoming, AppendedEvent @event, JsonObject content)
    {
        // Observer delivery is at least once. The key names the source event, so a delivery repeated after a lost
        // checkpoint finds the copy already in the inbox and appends nothing.
        var toAppend = ToAppend(@event, content);

        return await state.InboxSequence.AppendForwardedFromSubscription(
            toAppend,
            ForwardKey(state.DeliveryKey, incoming, state.ReplayEpoch),
            @event.Context.CorrelationId,
            @event.Context.Causation,
            @event.Context.CausedBy,
            ConcurrencyScope.None);
    }

    async Task<EventStoreSubscriptionDefinition?> ResolveDefinition(EventStoreName targetEventStore)
    {
        // Read committed policy, not the manager grain: replay/reconciliation can await this delivery.
        // Resolve on every batch so an old Compatibility job also observes a deliberate mode update.
        var target = storage.GetEventStore(targetEventStore);
        var subscriptionId = EventStoreSubscriptionObserverIds.GetSubscriptionId(_key.ObserverId, targetEventStore);
        EventStoreSubscriptionId legacyId = _key.ObserverId;
        EventStoreSubscriptionId[] ids = subscriptionId is null ? [legacyId] : [subscriptionId, legacyId];
        EventStoreSubscriptionDefinition? definition = null;
        EventStoreSubscriptionDefinition? inOtherCasing = null;
        foreach (var id in ids)
        {
            var published = await target.EventStoreSubscriptions.Get(id);
            if (IsDefinitionOf(published, id))
            {
                definition = published;
                break;
            }

            if (IsDefinitionInOtherCasing(published, id))
            {
                inOtherCasing ??= published;
            }
        }

        // The published definition is a copy of the committed registration. It can be missing, or still name an earlier source,
        // while the registration is live for this one. Skipping would then acknowledge the events without forwarding them, so
        // the registration decides.
        if (definition is null)
        {
            (definition, var registeredInOtherCasing) = await ResolveRegisteredDefinition(target, targetEventStore, ids);
            definition ??= await UnlessSourceIsAnotherStore(registeredInOtherCasing ?? inOtherCasing);
        }

        if (definition?.GenerationDelivery == EventGenerationDelivery.Pinned)
        {
            EventStoreSubscriptionGenerationValidation.ValidatePins(definition.EventTypes);
        }

        return definition;
    }

    async Task<EventStoreSubscriptionDefinition?> UnlessSourceIsAnotherStore(EventStoreSubscriptionDefinition? inOtherCasing)
    {
        if (inOtherCasing is null)
        {
            return null;
        }

        // Read the names on every batch: registering another spelling can make the source ambiguous.
        var registered = (await storage.GetEventStores())
            .Where(name => CaseInsensitiveEventStoreNameComparer.Instance.Equals(name, _key.EventStore))
            .Distinct()
            .ToArray();
        if (registered.Length > 1)
        {
            foreach (var name in registered)
            {
                if (await storage.CompareNamespaceDatabases(_key.EventStore, name, _key.Namespace) != NamespaceDatabaseComparison.Same)
                {
                    throw new EventStoreSubscriptionSourceIsAmbiguous(inOtherCasing.Identifier, inOtherCasing.SourceEventStore, _key.EventStore, registered);
                }
            }
        }

        return inOtherCasing;
    }

    async Task<(EventStoreSubscriptionDefinition? Definition, EventStoreSubscriptionDefinition? InOtherCasing)> ResolveRegisteredDefinition(IEventStoreStorage target, EventStoreName targetEventStore, IEnumerable<EventStoreSubscriptionId> ids)
    {
        // The proof only decides who is recorded as the creator, which forwarding does not use.
        var history = new EventStoreSubscriptionHistory(target, ServiceProvider.GetService<IEventSerializer>(), null);
        EventStoreSubscriptionDefinition? inOtherCasing = null;
        foreach (var id in ids)
        {
            var key = (targetEventStore, id);
            if (_notRegisteredThrough.TryGetValue(key, out var tail) && await history.TailOf(id) == tail)
            {
                continue;
            }

            var epoch = await history.ReadMutationEpoch();
            if (epoch is { IsMutating: false } && _otherCasingThrough.TryGetValue(key, out var remembered) && remembered.Epoch == epoch &&
                await history.TailOf(id) == remembered.Tail)
            {
                inOtherCasing ??= remembered.Definition;
                continue;
            }

            _otherCasingThrough.Remove(key);
            var committed = await history.Read(id);
            if (IsDefinitionOf(committed.Definition, id))
            {
                _notRegisteredThrough.Remove(key);
                return (committed.Definition, null);
            }

            if (committed.Definition is { } definition && IsDefinitionInOtherCasing(definition, id))
            {
                _notRegisteredThrough.Remove(key);
                if (epoch is { IsMutating: false })
                {
                    _otherCasingThrough[key] = (committed.Tail, epoch, definition);
                }

                inOtherCasing ??= definition;
                continue;
            }

            _notRegisteredThrough[key] = committed.Tail;
        }

        return (null, inOtherCasing);
    }

    bool IsDefinitionOf(EventStoreSubscriptionDefinition? definition, EventStoreSubscriptionId id) =>
        definition is not null && definition.Identifier.Value == id.Value && definition.SourceEventStore == _key.EventStore;

    bool IsDefinitionInOtherCasing(EventStoreSubscriptionDefinition? definition, EventStoreSubscriptionId id) =>
        definition is not null && definition.Identifier.Value == id.Value && definition.SourceEventStore != _key.EventStore
            && CaseInsensitiveEventStoreNameComparer.Instance.Equals(definition.SourceEventStore, _key.EventStore);

    bool IsForSubscription(EventStoreSubscriptionDefinition? definition, HashSet<EventTypeId> subscribedTypes, AppendedEvent incoming)
    {
        // Not for this subscription: neither a matching published definition nor a live registration (fail closed - a removed
        // subscription whose observer could not be revoked must not keep forwarding unfiltered), a malformed source namespace
        // (defense in depth behind the manager revoking the observer), or a type or tag mismatch.
        if (definition is null)
        {
            logger.NoDefinitionForObserver(_key);
            return false;
        }

        // Membership is by type: a different generation of a member type is released at the target pin.
        var type = incoming.Context.EventType.Id;
        return SubscriptionObservation.Observes(_key.Namespace)
            && (type == GlobalEventTypes.Redaction || subscribedTypes.Contains(type))
            && EventStoreSubscriptionTagFilter.Matches(definition.NamedTags, incoming.Context.NamedTags);
    }

    async Task<(AppendedEvent Event, AppendResult Result)> ForwardEvent(AppendedEvent incoming, ForwardingState state, Dictionary<EventTypeId, EventType>? pins = null, PreparedForward? prepared = null)
    {
        var (@event, content) = prepared ?? await Prepare(incoming, state, pins);
        var result = await AppendToInbox(state, incoming, @event, content);

        // The copy of this source event is already in the inbox but under another generation of its event type, which
        // happens when the target registered a newer generation after a checkpoint was lost. A generation conflict says
        // nothing about the content, so it is not acknowledged on its own: the event is released again at the generation
        // the inbox holds and appended with the same key, which makes append-once compare content, routing and protected
        // values at a common generation. Only that comparison can acknowledge it; a generation that cannot be produced,
        // or any difference, fails the partition.
        if (pins is null && result.Conflicts.Any() && result.Conflicts.All(conflict => conflict.Reason == IdempotencyConflictReason.Generation))
        {
            var stored = result.Conflicts.First().StoredEventType;
            var matchingPins = new Dictionary<EventTypeId, EventType>(state.Pins) { [stored.Id] = stored };
            return await ForwardEvent(incoming, state, matchingPins);
        }

        // On the comparison at the stored generation only a verified AlreadyAppended acknowledges. An outcome after an
        // erasure settled without verifying an erased protected value, so it fails closed. A Committed outcome is fine: with
        // no receipt for the key this is the first forward of this source event, written at the generation it was released at.
        if (pins is not null && result.Result.IsSuccess && result.Outcome == AppendOutcome.AlreadyAppendedAfterErasure)
        {
            return (@event, AppendResult.Failed(@event.Context.CorrelationId, [new AppendError("The copy in the inbox could not be verified against an erased value")]));
        }

        // Any other conflict (the same source event would now be copied differently) fails the partition: it is never
        // acknowledged as forwarded, so a changed or redacted copy is not silently dropped.
        return (@event, result.Result);
    }

    ObserverSubscriberResult FailAppend(ForwardingState state, AppendedEvent @event, AppendResult appendResult, EventSequenceId inboxSequenceId)
    {
        var failureKind = DescribeFailureKind(appendResult);
        logger.FailedForwardingEvent(_key, state.TargetEventStore, inboxSequenceId, @event.Context.EventType.Id, failureKind);
        return ObserverSubscriberResult.Failed(
            state.LastForwarded,
            $"Inbox append {failureKind} for event type '{@event.Context.EventType.Id}'{AppendViolationDescription.DescribeViolations(appendResult)}");
    }

    async Task<JsonObject> MapToTargetSchema(
        JsonObject content,
        EventType eventType,
        Dictionary<EventType, JsonSchema?> targetSchemas,
        EventStoreName targetEventStore)
    {
        if (!targetSchemas.TryGetValue(eventType, out var schema))
        {
            var eventTypes = storage.GetEventStore(targetEventStore).EventTypes;
            schema = await eventTypes.HasFor(eventType.Id, eventType.Generation)
                ? (await eventTypes.GetFor(eventType.Id, eventType.Generation)).Schema
                : null;
            targetSchemas[eventType] = schema;
        }

        return schema is null ? content : EventStoreSubscriptionContentCasing.Map(content, schema);
    }

    JsonObject SerializeContent(System.Dynamic.ExpandoObject content)
    {
        var json = JsonSerializer.Serialize(content, jsonSerializerOptions);
        return JsonNode.Parse(json) as JsonObject ?? new JsonObject();
    }

    async Task CopyEncryptionKeyIfMissingForTargetStore(Subject subject, EventStoreName targetEventStore, EventStoreNamespaceName targetNamespace)
    {
        var identifier = new EncryptionKeyIdentifier(subject.Value);
        var targetHasKey = await encryptionKeyStorage.HasFor(targetEventStore, targetNamespace, identifier);
        if (targetHasKey)
        {
            return;
        }

        // The target may have erased this subject. Copying the source key in is precisely how an erased key came
        // back before the fence existed - the copy happens because the target holds no key, which is the state an
        // erasure creates. The store refuses the write regardless; asking first is what turns a thrown exception
        // into a logged refusal for the common case, so forwarding of the subject's non-PII events keeps flowing.
        if (await ReleaseKeys.GetErasureForRelease(encryptionKeyStorage, targetEventStore, targetNamespace, identifier) is { NewKeyAllowed: false })
        {
            logger.SkippedCopyingEncryptionKeyToErasedEventStore(_key.EventStore, targetEventStore, targetNamespace);
            return;
        }

        var sourceKey = await ReleaseKeys.TryGetForRelease(encryptionKeyStorage, _key.EventStore, _key.Namespace, identifier);
        if (sourceKey is null)
        {
            return;
        }

        // Idempotently place the source key in the target store. GetOrAddFor keeps any key the target already
        // has and otherwise persists the source key as the initial revision, so concurrent forwarded events for
        // the same subject — or a replay — converge on a single revision instead of minting duplicate revisions.
        await encryptionKeyStorage.GetOrAddFor(targetEventStore, targetNamespace, identifier, sourceKey);

        // The propagation is otherwise invisible: nothing in the API tells an operator that a second event store
        // now holds this subject's key, and right-to-erasure reaches exactly the one event store it is asked for.
        // The identifier is deliberately not written. It is the compliance subject, which defaults to the event
        // source id and is a natural person in the common case, and a log line naming it is unencrypted personal
        // data that outlives the crypto-shred this whole feature exists to perform. The pair of event stores and
        // the namespace are what an operator needs to know a copy happened and where to look.
        logger.CopiedEncryptionKeyToTargetEventStore(_key.EventStore, targetEventStore, targetNamespace);
    }

    sealed record PreparedForward(AppendedEvent Event, JsonObject Content);

    sealed record ForwardEntry(AppendedEvent Incoming, PreparedForward? Prepared);

    sealed class ForwardGroup
    {
        public List<ForwardEntry> Entries { get; } = [];

        public bool Shares(AppendedEvent @event)
        {
            var first = Entries.Find(entry => entry.Prepared is not null)?.Prepared!.Event.Context;
            return first is null
                || (first.CorrelationId == @event.Context.CorrelationId
                    && first.CausedBy == @event.Context.CausedBy
                    && first.Causation.SequenceEqual(@event.Context.Causation));
        }
    }

    sealed class ForwardingState(ObserverKey deliveryKey, IEventSequence inboxSequence, EventStoreName targetEventStore, EventStoreNamespaceName targetNamespace, EventStoreSubscriptionTargetGeneration generation)
    {
        public ObserverKey DeliveryKey { get; set; } = deliveryKey;

        public IEventSequence InboxSequence { get; set; } = inboxSequence;

        public EventStoreName TargetEventStore { get; } = targetEventStore;

        public EventStoreNamespaceName TargetNamespace { get; } = targetNamespace;

        public Dictionary<EventTypeId, EventType> Pins { get; set; } = [];

        public EventStoreSubscriptionTargetGeneration Generation { get; } = generation;

        public Dictionary<EventType, JsonSchema?> TargetSchemas { get; } = [];

        public HashSet<Subject> CopiedSubjects { get; } = [];

        public EventSequenceNumber LastForwarded { get; set; } = EventSequenceNumber.Unavailable;

        public ReplayEpoch? ReplayEpoch { get; init; }
    }
}
