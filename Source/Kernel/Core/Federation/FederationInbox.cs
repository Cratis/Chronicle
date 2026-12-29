// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Sinks;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.DependencyInjection;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Appends federated events to the inbox the same way event store subscriptions do, and finds the newest event federated for the binding's logical source.
/// </summary>
/// <param name="grainFactory">The grain factory.</param>
/// <param name="storage">The storage.</param>
/// <param name="namespaceCasing">The namespace casing.</param>
/// <param name="timeProvider">The time provider.</param>
[Singleton]
public class FederationInbox(
    IGrainFactory grainFactory,
    IStorage storage,
    INamespaceCasing namespaceCasing,
    TimeProvider? timeProvider = null) : IFederationInbox
{
    const int ResumeScanPageSize = 256;

    readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc/>
    /// <remarks>
    /// The scan works backward in pages without a fixed lookback. Capping it would restart the link at zero
    /// if too many unrelated inbox events followed the last federated event.
    /// </remarks>
    public async Task<FederationResumePoint?> GetResumePoint(FederationBindingState binding)
    {
        var (targetEventStore, targetNamespace) = await Resolve(binding);
        var sequence = storage.GetEventStore(targetEventStore).GetNamespace(targetNamespace).GetEventSequence(InboxId(binding));
        var end = await sequence.GetTailSequenceNumber();
        while (end.IsActualValue)
        {
            var start = end.Value >= ResumeScanPageSize - 1 ? end - (ResumeScanPageSize - 1) : EventSequenceNumber.First;
            var resumePoint = await FindResumePointInPage(sequence, start, end, binding.LogicalSource);
            if (resumePoint is not null || start == EventSequenceNumber.First)
            {
                return resumePoint;
            }

            end = start - 1;
        }

        return null;
    }

    /// <inheritdoc/>
    public async Task<string?> Append(FederationBindingState binding, string originEventStore, FederatedEvent @event)
    {
        var (targetEventStore, targetNamespace) = await Resolve(binding);
        var inbox = grainFactory.GetEventSequence(InboxId(binding), targetEventStore, targetNamespace);

        var content = JsonNode.Parse(@event.Content) as JsonObject ?? [];
        var eventType = new EventType(new EventTypeId(@event.EventType.Split('+')[0]), new EventTypeGeneration(@event.Generation));

        // The producer may name the properties of the type another way than this store does (a client's naming policy decides), and
        // this store's schema is the one the append validates against.
        var held = (await storage.GetEventStore(targetEventStore).EventTypes.GetFor([eventType])).FirstOrDefault();
        if (held is not null)
        {
            FederatedContentCasing.Conform(content, held.Schema);
        }

        var eventToAppend = new EventToAppend(
            new EventSourceType(@event.EventSourceType),
            new EventSourceId(@event.EventSourceId),
            new EventStreamType(@event.EventStreamType),
            new EventStreamId(@event.EventStreamId),
            eventType,
            [.. @event.Tags.Select(_ => new Tag(_))],
            content,
            @event.Occurred,
            new Subject(@event.Subject))
        {
            NamedTags = [.. (@event.NamedTags ?? []).Select(_ => new NamedTag(new TagName(_.Name), _.Value))]
        };
        var publicationId = PublicationIdentity.For(
            "federation-inbox",
            binding.LogicalSource,
            originEventStore,
            @event.SequenceNumber.ToString(CultureInfo.InvariantCulture));
        var fingerprint = PublicationIdentity.Fingerprint([
            @event.EventType,
            @event.Generation.ToString(CultureInfo.InvariantCulture),
            @event.EventSourceType,
            @event.EventSourceId,
            @event.EventStreamType,
            @event.EventStreamId,
            @event.Subject,
            @event.Occurred.ToString("O", CultureInfo.InvariantCulture),
            @event.Content,
            .. @event.Tags,
            .. (@event.NamedTags ?? []).OrderBy(_ => _.Name, StringComparer.Ordinal).ThenBy(_ => _.Value, StringComparer.Ordinal).Select(_ => $"{_.Name}={_.Value}")]);
        var result = await inbox.AppendPublication(
            publicationId,
            fingerprint,
            eventToAppend,
            new CorrelationId(Guid.TryParse(@event.CorrelationId, out var correlationId) ? correlationId : Guid.NewGuid()),
            [FederationCausation.Create(originEventStore, @event.SequenceNumber, binding.LogicalSource, _timeProvider.GetUtcNow())],
            Identity.System);

        if (result.IsSuccess)
        {
            return null;
        }

        return result switch
        {
            { HasConstraintViolations: true } => $"Inbox append constraint violation for event type '{eventType.Id}'{AppendViolationDescription.DescribeViolations(result)}",
            { HasConcurrencyViolations: true } => "Inbox append concurrency violation",
            _ => "Inbox append error"
        };
    }

    static EventSequenceId InboxId(FederationBindingState binding) => new($"{EventSequenceId.InboxPrefix}{binding.LogicalSource}");

    static async Task<FederationResumePoint?> FindResumePointInPage(
        IEventSequenceStorage sequence,
        EventSequenceNumber start,
        EventSequenceNumber end,
        string logicalSource)
    {
        using var cursor = await sequence.GetRange(start, end);
        var page = new List<AppendedEvent>(ResumeScanPageSize);
        while (await cursor.MoveNext())
        {
            page.AddRange(cursor.Current);
        }

        return page.OrderByDescending(@event => @event.Context.SequenceNumber.Value)
            .Select(@event => FederationCausation.Read(@event.Context.Causation, logicalSource))
            .FirstOrDefault(resumePoint => resumePoint is not null);
    }

    async Task<(EventStoreName EventStore, EventStoreNamespaceName Namespace)> Resolve(FederationBindingState binding)
    {
        var eventStore = new EventStoreName(binding.TargetEventStore);
        return (eventStore, await namespaceCasing.Canonicalize(eventStore, new EventStoreNamespaceName(binding.TargetNamespace)));
    }
}
