// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Schemas;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.EventSequences.Branches;

/// <content>
/// Writes, which only ever reach the branch's own events, and the generations of stored events, which belong to the
/// sequence holding the event.
/// </content>
public partial class BranchEventSequenceStorage : IEventPublicationStorage
{
    /// <inheritdoc/>
    public bool SupportsRevisionTracking => own.SupportsRevisionTracking;

    IEventPublicationStorage Publications => own as IEventPublicationStorage ?? throw new BranchEventPublicationsNotSupported();

    /// <inheritdoc/>
    public string? SerializeContentForVerification(ExpandoObject content, JsonSchema schema) => own.SerializeContentForVerification(content, schema);

    /// <inheritdoc/>
    public Task EnsureIndexes() => own.EnsureIndexes();

    /// <inheritdoc/>
    public Task<EventSequenceState> GetState() => own.GetState();

    /// <inheritdoc/>
    public Task SaveState(EventSequenceState state) => own.SaveState(state);

    /// <inheritdoc/>
    public Task<Result<AppendedEvent, DuplicateEventSequenceNumber>> Append(
        EventSequenceNumber sequenceNumber,
        EventSourceType eventSourceType,
        EventSourceId eventSourceId,
        EventStreamType eventStreamType,
        EventStreamId eventStreamId,
        EventType eventType,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        IEnumerable<IdentityId> causedByChain,
        IEnumerable<Tag> tags,
        DateTimeOffset occurred,
        IDictionary<EventTypeGeneration, ExpandoObject> content,
        IDictionary<EventTypeGeneration, EventHash> contentHashes,
        Subject? subject = null) =>
        own.Append(sequenceNumber, eventSourceType, eventSourceId, eventStreamType, eventStreamId, eventType, correlationId, causation, causedByChain, tags, occurred, content, contentHashes, subject);

    /// <inheritdoc/>
    public Task<Result<AppendedEvent, DuplicateEventSequenceNumber>> Append(
        EventSequenceNumber sequenceNumber,
        EventSourceType eventSourceType,
        EventSourceId eventSourceId,
        EventStreamType eventStreamType,
        EventStreamId eventStreamId,
        EventType eventType,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        IEnumerable<IdentityId> causedByChain,
        IEnumerable<Tag> tags,
        DateTimeOffset occurred,
        IDictionary<EventTypeGeneration, ExpandoObject> content,
        IDictionary<EventTypeGeneration, EventHash> contentHashes,
        Subject? subject,
        IReadOnlyCollection<NamedTag> namedTags) =>
        own.Append(sequenceNumber, eventSourceType, eventSourceId, eventStreamType, eventStreamId, eventType, correlationId, causation, causedByChain, tags, occurred, content, contentHashes, subject, namedTags);

    /// <inheritdoc/>
    public Task<Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>> AppendMany(IEnumerable<EventToAppendToStorage> events) => own.AppendMany(events);

    /// <inheritdoc/>
    public Task<Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>> AppendManyWithNamedTags(IEnumerable<EventToAppendToStorage> events) => own.AppendManyWithNamedTags(events);

    /// <inheritdoc/>
    public Task Revise(EventSequenceNumber sequenceNumber, EventType eventType, CorrelationId correlationId, IEnumerable<Causation> causation, IEnumerable<IdentityId> causedByChain, DateTimeOffset occurred, ExpandoObject content, EventHash hash) =>
        own.Revise(sequenceNumber, eventType, correlationId, causation, causedByChain, occurred, content, hash);

    /// <inheritdoc/>
    public Task<AppendedEvent> Redact(EventSequenceNumber sequenceNumber, RedactionReason reason, CorrelationId correlationId, IEnumerable<Causation> causation, IEnumerable<IdentityId> causedByChain, DateTimeOffset occurred) =>
        own.Redact(sequenceNumber, reason, correlationId, causation, causedByChain, occurred);

    /// <inheritdoc/>
    public Task<IEnumerable<EventType>> Redact(EventSourceId eventSourceId, RedactionReason reason, IEnumerable<EventType>? eventTypes, CorrelationId correlationId, IEnumerable<Causation> causation, IEnumerable<IdentityId> causedByChain, DateTimeOffset occurred) =>
        own.Redact(eventSourceId, reason, eventTypes, correlationId, causation, causedByChain, occurred);

    /// <inheritdoc/>
    public async Task ReplaceGenerationContent(EventSequenceNumber sequenceNumber, IDictionary<EventTypeGeneration, ExpandoObject> content) =>
        await (await Holding(sequenceNumber)).ReplaceGenerationContent(sequenceNumber, content);

    /// <inheritdoc/>
    public async Task<StoredEventGenerations?> GetStoredGenerations(EventSequenceNumber sequenceNumber) =>
        await (await Holding(sequenceNumber)).GetStoredGenerations(sequenceNumber);

    /// <inheritdoc/>
    public async Task<bool> TryAddGenerations(StoredEventGenerations observed, IEnumerable<GenerationToAdd> generations) =>
        await (await Holding(observed.SequenceNumber)).TryAddGenerations(observed, generations);

    /// <inheritdoc/>
    public Task<Option<EventPublicationReceipt>> TryGetPublication(EventPublication publication) => Publications.TryGetPublication(publication);

    /// <inheritdoc/>
    public Task<IReadOnlyDictionary<string, StoredEventPublication>> TryGetPublications(IEnumerable<string> identities) => Publications.TryGetPublications(identities);

    /// <inheritdoc/>
    public Task<Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure>> AppendManyWithIdentities(IEnumerable<EventToAppendToStorage> events) => Publications.AppendManyWithIdentities(events);

    /// <inheritdoc/>
    public Task<Result<EventPublicationReceipt, DuplicateEventSequenceNumber>> AppendPublication(EventPublication publication, EventToAppendToStorage @event) =>
        Publications.AppendPublication(publication, @event);

    async Task<IEventSequenceStorage> Holding(EventSequenceNumber sequenceNumber)
    {
        var fork = await ForkPoint();
        return fork is { IsActualValue: true } actual && IsUpTo(sequenceNumber, actual) ? origin : own;
    }
}
