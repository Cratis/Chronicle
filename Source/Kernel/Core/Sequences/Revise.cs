// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Arc.Authorization;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Events.EventSequences;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Migrations;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Represents the command for revising the content of an already appended event.
/// </summary>
/// <param name="EventStore">The event store the sequence belongs to.</param>
/// <param name="Namespace">The namespace within the event store.</param>
/// <param name="EventSequenceId">The event sequence holding the event.</param>
/// <param name="SequenceNumber">The sequence number of the event to revise.</param>
/// <param name="EventType">The type of the event being revised.</param>
/// <param name="Content">The revised content, as serialized JSON.</param>
/// <param name="Causation">Optional caller-supplied causation chain. Defaults to the request causation when not provided.</param>
/// <param name="CausedBy">Optional identity for application callers. Chronicle users are always recorded as the current principal.</param>
/// <remarks>
/// A revision does not rewrite history - the original content is kept alongside the revision, so what the event
/// said before stays answerable.
/// <para>
/// Content travels as a JSON string rather than <see cref="JsonObject"/> because protobuf-net
/// has no serializer for that BCL type - it has no plain reflectable shape, so the gRPC contract generated from this
/// command would produce a field nothing can actually put on the wire.
/// </para>
/// </remarks>
[Command]
[BelongsTo(WellKnownServices.EventSequences)]
public record Revise(
    EventStoreName EventStore,
    EventStoreNamespaceName Namespace,
    Concepts.EventSequences.EventSequenceId EventSequenceId,
    ulong SequenceNumber,
    EventType EventType,
    string Content,
    IEnumerable<Causation>? Causation = default,
    Identity? CausedBy = default)
{
    /// <summary>
    /// Handles the command by requesting the revision of the event.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/> to append the revision request through.</param>
    /// <param name="causation">The <see cref="RequestCausation"/> describing the request behind the append.</param>
    /// <param name="principalAccessor">The <see cref="ICurrentPrincipalAccessor"/> resolving who is revising.</param>
    /// <param name="storage">Storage for the original event and revision schema.</param>
    /// <param name="metadataManager">The metadata manager protecting the revision request.</param>
    /// <param name="correlationId">The server-generated correlation identifier for the revision request.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// A reactor picks up the resulting <see cref="EventRevised"/> and performs the actual in-place update, rather
    /// than the revision happening synchronously here.
    /// </remarks>
    /// <exception cref="InvalidRevisionEventType">The revision type differs from the original event type.</exception>
    public async Task Handle(
        IGrainFactory grainFactory,
        RequestCausation causation,
        ICurrentPrincipalAccessor principalAccessor,
        IStorage storage,
        IJsonSchemaMetadataManager metadataManager,
        [GeneratedValue] CorrelationId correlationId)
    {
        var eventStore = storage.GetEventStore(EventStore);
        var original = await eventStore.GetNamespace(Namespace).GetEventSequence(EventSequenceId).GetEventAt(SequenceNumber);
        EnsureRevisionAllowed(original.Context.EventType.Id.Value);
        if (original.Context.EventType.Id != EventType.Id)
        {
            throw new InvalidRevisionEventType(SequenceNumber, original.Context.EventType.Id, EventType.Id);
        }

        var definition = await eventStore.EventTypes.GetDefinition(EventType.Id);
        var protectionSchema = GenerationProtectionSchemas.For(definition, EventType.Generation);
        var subject = original.Context.Subject?.IsSet == true ? original.Context.Subject.Value : original.Context.EventSourceId.Value;
        var protectedContent = await metadataManager.Apply(EventStore, Namespace, protectionSchema, subject, JsonNode.Parse(Content)!.AsObject());
        var systemEventSequence = grainFactory.GetSystemEventSequence(EventStore, Namespace);
        await systemEventSequence.Append(
            (EventSourceId)EventSequenceId.Value,
            new EventRevised(
                EventSequenceId,
                SequenceNumber,
                EventType.ToChronicle(),
                protectedContent.ToJsonString()),
            correlationId: correlationId,
            causation: Causation?.ToChronicle() ?? causation.GetCurrentChain(),
            causedBy: principalAccessor.Current.ResolveCausedBy(CausedBy));
    }

    void EnsureRevisionAllowed(string originalType)
    {
        if (!SystemSequenceAppendRules.IsSystem(EventSequenceId))
        {
            return;
        }

        if (SystemSequenceAppendRules.IsServerOwned(EventStore, originalType) || SystemSequenceAppendRules.IsServerOwned(EventStore, EventType.Id))
        {
            throw new InvalidOperationException(SystemSequenceAppendRules.RevisionRefusal);
        }
    }
}
