// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Represents an implementation of <see cref="IFederationPullService"/>.
/// </summary>
/// <remarks>
/// The caller is identified solely by the client certificate of the connection: its pin must belong to an active grant
/// that covers the requested event store and namespace. Everything else, including a disabled federation, an unknown or
/// revoked pin, and a grant for another store or namespace, gives the same empty <see cref="FederatedEventBatchStatus.Denied"/>
/// answer so nothing about what exists can be learned.
/// <para>
/// An event is delivered only when its event type is registered as public in the producer event store, is permitted by the
/// grant, is addressed to one of the audiences the grant is limited to (when it is limited), and is wanted by the consumer.
/// Event types whose schema carries protected personal data (PII, encrypted properties) are skipped, counted and never
/// forwarded, unless the grant lists the event type as one that may carry protected values. Then the values are released
/// (decrypted) with the subject key of the producer and travel over the mutually authenticated link, and the consumer
/// protects them again under its own key for the same subject, so each side erases independently.
/// </para>
/// </remarks>
/// <param name="caller">The <see cref="IFederationCaller"/> giving the presented client certificate.</param>
/// <param name="peerAdmission">The <see cref="IFederationPeerAdmission"/> admitting a hosted peer when no pinned grant matches.</param>
/// <param name="registry">The <see cref="IFederationRegistry"/> holding the grants.</param>
/// <param name="status">The <see cref="IFederationStatus"/> to record on.</param>
/// <param name="storage">The <see cref="IStorage"/> to read the outbox and event types from.</param>
/// <param name="expandoObjectConverter">The <see cref="IExpandoObjectConverter"/> for turning event content into JSON.</param>
/// <param name="schemaMetadataManager">The <see cref="IJsonSchemaMetadataManager"/> releasing protected values of event types a grant opts in.</param>
/// <param name="rateLimiter">The <see cref="FederationRateLimiter"/>.</param>
/// <param name="metrics">The <see cref="FederationMetrics"/>.</param>
/// <param name="options">The <see cref="IOptions{TOptions}"/> of <see cref="ChronicleOptions"/>.</param>
/// <param name="logger">The <see cref="ILogger{TCategoryName}"/>.</param>
[Singleton]
public class FederationPullService(
    IFederationCaller caller,
    IFederationPeerAdmission peerAdmission,
    IFederationRegistry registry,
    IFederationStatus status,
    IStorage storage,
    IExpandoObjectConverter expandoObjectConverter,
    IJsonSchemaMetadataManager schemaMetadataManager,
    FederationRateLimiter rateLimiter,
    FederationMetrics metrics,
    IOptions<ChronicleOptions> options,
    ILogger<FederationPullService> logger) : IFederationPullService
{
    /// <summary>
    /// The most events inspected for one pull, as a multiple of the page size, so a long run of events the peer may not
    /// receive costs a bounded amount of work per pull while <see cref="FederatedEventBatch.NextSequenceNumber"/> still advances.
    /// </summary>
    internal const int ScanFactor = 10;

    /// <summary>
    /// The upper bound on events inspected for one pull.
    /// </summary>
    internal const int MaxScan = 10_000;

    /// <summary>
    /// The content byte budget of one batch, to stay within message size limits. At least one event is always returned.
    /// </summary>
    internal const long MaxBatchBytes = 4 * 1024 * 1024;

    /// <inheritdoc/>
    public async Task<FederatedEventBatch> Pull(string eventStore, string @namespace, ulong fromSequenceNumber, int limit, IEnumerable<string> eventTypes)
    {
        var federation = options.Value.Federation;
        if (!federation.Enabled)
        {
            return Denied(FederationMetrics.UnknownLink, "federation is disabled", fromSequenceNumber);
        }

        var pin = PinOf(caller.ClientCertificate);
        if (pin is null)
        {
            return Denied(FederationMetrics.UnknownLink, "no usable client certificate", fromSequenceNumber);
        }

        var pinned = (await registry.FindActiveGrants(pin))
            .Where(grant => !grant.Revoked && PinMatches(grant, pin))
            .ToArray();
        var grants = pinned
            .Where(grant =>
                string.Equals(grant.EventStore, eventStore, StringComparison.Ordinal) &&
                grant.Namespaces.Contains(@namespace, StringComparer.Ordinal))
            .OrderBy(grant => grant.Id, StringComparer.Ordinal)
            .ToArray();
        string linkId;
        FederationGrant[] permitted;
        if (grants.Length > 0)
        {
            linkId = grants[0].Id;
            permitted = [.. grants.Select(ToGrant)];
        }
        else if (pinned.Length > 0)
        {
            // A pinned peer is only ever served by its pinned grants, never widened by a hosted policy.
            return Denied(FederationMetrics.UnknownLink, "no active grant covers the request", fromSequenceNumber);
        }
        else
        {
            // Not a pinned peer: a hosted peer is admitted by chain, registry and the policy of its subject, and the target
            // comes from that policy alone.
            var hosted = await AdmitHostedPeer(eventStore, @namespace);
            if (hosted is null)
            {
                return Denied(FederationMetrics.UnknownLink, "no active grant covers the request", fromSequenceNumber);
            }

            (linkId, eventStore, @namespace, permitted) = (hosted.LinkId, hosted.EventStore, hosted.Namespace, [hosted.Grant]);
        }

        var limits = federation.Limits;
        if (!rateLimiter.TryBegin(linkId, limits.MaxEventsPerSecond, limits.MaxBytesPerSecond))
        {
            status.RecordThrottled(linkId);
            metrics.Throttled(linkId);
            logger.PullThrottled(linkId);
            return Empty(FederatedEventBatchStatus.Throttled, string.Empty, fromSequenceNumber, 0);
        }

        return await Read(linkId, eventStore, @namespace, fromSequenceNumber, limit, eventTypes, permitted);
    }

    /// <inheritdoc/>
    public async Task<FederatedEventBatch> Read(
        string linkId,
        string eventStore,
        string @namespace,
        ulong fromSequenceNumber,
        int limit,
        IEnumerable<string> eventTypes,
        IReadOnlyList<FederationGrant> permitted)
    {
        var limits = options.Value.Federation.Limits;
        var wanted = eventTypes?.Where(_ => !string.IsNullOrEmpty(_)).ToHashSet(StringComparer.Ordinal) ?? [];
        var pageSize = Math.Max(1, limit > 0 ? Math.Min(limit, limits.MaxBatchSize) : limits.MaxBatchSize);

        var eventStoreStorage = storage.GetEventStore(eventStore);
        var sequence = eventStoreStorage.GetNamespace(@namespace).GetEventSequence(EventSequenceId.Outbox);
        var tail = await sequence.GetTailSequenceNumber();
        if (!tail.IsActualValue || fromSequenceNumber > tail.Value)
        {
            var tailValue = tail.IsActualValue ? tail.Value : 0UL;
            return Empty(FederatedEventBatchStatus.Ok, eventStore, fromSequenceNumber, tailValue);
        }

        var window = (ulong)Math.Min(MaxScan, Math.Max(pageSize, pageSize * ScanFactor));
        var end = tail.Value - fromSequenceNumber >= window ? fromSequenceNumber + window - 1 : tail.Value;

        var decisions = new Dictionary<EventType, EventTypeDecision>();
        var skippedProtected = new Dictionary<string, int>(StringComparer.Ordinal);
        var forwardedProtected = new Dictionary<string, int>(StringComparer.Ordinal);
        var delivered = new List<FederatedEvent>();
        var bytes = 0L;
        var next = end + 1;

        using var cursor = await sequence.GetRange(fromSequenceNumber, end);
        var full = false;
        while (!full && await cursor.MoveNext())
        {
            foreach (var @event in cursor.Current)
            {
                var sequenceNumber = @event.Context.SequenceNumber.Value;
                if (wanted.Count > 0 && !wanted.Contains(@event.Context.EventType.Id.Value))
                {
                    continue;
                }

                if (!decisions.TryGetValue(@event.Context.EventType, out var decision))
                {
                    decision = await Decide(eventStoreStorage, @event.Context.EventType, permitted);
                    decisions[@event.Context.EventType] = decision;
                }

                if (decision.Schema is null)
                {
                    continue;
                }

                // Only a grant that covers the audience the event is addressed to may deliver it.
                var covering = decision.Grants.Where(_ => _.PermitsAudience(@event.Context.NamedTags)).ToArray();
                if (covering.Length == 0)
                {
                    continue;
                }

                var typeId = @event.Context.EventType.Id;
                if (decision.HasProtectedValues && !covering.Any(_ => _.PermitsProtected(typeId)))
                {
                    skippedProtected[typeId.Value] = skippedProtected.GetValueOrDefault(typeId.Value) + 1;
                    continue;
                }

                // What travels must be valid against the schema, because the receiving kernel validates it when it appends: an
                // integer enumeration is the integer, not the name a reader of the event would be given.
                var json = expandoObjectConverter.ToJsonObjectWithEnumerationValues(@event.Content, decision.Schema);
                var released = false;
                if (decision.HasProtectedValues)
                {
                    var subject = @event.Context.Subject is { IsSet: true } ? @event.Context.Subject.Value : @event.Context.EventSourceId.Value;
                    json = await schemaMetadataManager.Release(
                        new EventStoreName(eventStore),
                        new EventStoreNamespaceName(@namespace),
                        decision.Schema,
                        subject,
                        json);
                    released = true;
                }

                var content = json.ToJsonString();
                var size = Encoding.UTF8.GetByteCount(content);
                if (delivered.Count > 0 && bytes + size > MaxBatchBytes)
                {
                    next = sequenceNumber;
                    full = true;
                    break;
                }

                delivered.Add(ToFederatedEvent(@event, content));
                bytes += size;
                if (released)
                {
                    forwardedProtected[typeId.Value] = forwardedProtected.GetValueOrDefault(typeId.Value) + 1;
                }

                if (delivered.Count >= pageSize)
                {
                    next = sequenceNumber + 1;
                    full = true;
                    break;
                }
            }
        }

        var skipped = skippedProtected.Values.Sum();
        if (skipped > 0)
        {
            metrics.SkippedProtected(linkId, skipped);
            foreach (var (id, count) in skippedProtected)
            {
                logger.SkippedProtected(count, id, linkId);
            }
        }

        var forwarded = forwardedProtected.Values.Sum();
        if (forwarded > 0)
        {
            metrics.ForwardedProtected(linkId, forwarded);
            foreach (var (id, count) in forwardedProtected)
            {
                logger.ForwardedProtected(count, id, linkId);
            }
        }

        rateLimiter.Consume(linkId, delivered.Count, bytes);
        status.RecordPull(linkId, delivered.Count, bytes);
        metrics.Delivered(linkId, delivered.Count, bytes);

        return new FederatedEventBatch(FederatedEventBatchStatus.Ok, eventStore, delivered, next, tail.Value);
    }

    static CertificatePin? PinOf(System.Security.Cryptography.X509Certificates.X509Certificate2? certificate)
    {
        if (certificate is null)
        {
            return null;
        }

        try
        {
            return CertificatePin.From(certificate);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    static bool PinMatches(FederationGrantState grant, CertificatePin pin)
    {
        try
        {
            return CertificatePin.Parse(grant.ClientPin).Equals(pin);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    static FederationGrant ToGrant(FederationGrantState state) =>
        new(
            state.AllPublic,
            state.EventTypes.Select(_ => new EventTypeId(_)).ToHashSet(),
            state.Audiences ?? [],
            (state.ProtectedEventTypes ?? []).Select(_ => new EventTypeId(_)).ToHashSet());

    static FederatedEvent ToFederatedEvent(AppendedEvent @event, string content)
    {
        var context = @event.Context;
        return new FederatedEvent(
            context.SequenceNumber.Value,
            context.EventType.Id.Value,
            context.EventType.Generation.Value,
            context.EventSourceType.Value,
            context.EventSourceId.Value,
            context.EventStreamType.Value,
            context.EventStreamId.Value,
            context.Occurred,
            context.CorrelationId.Value.ToString(),
            context.Subject is { IsSet: true } ? context.Subject.Value : string.Empty,
            content,
            [.. context.Tags.Select(_ => _.Value)],
            [.. context.NamedTags.Select(_ => new FederatedNamedTag(_.Name.Value, _.Value))]);
    }

    static FederatedEventBatch Empty(string status, string originEventStore, ulong next, ulong tail) =>
        new(status, originEventStore, [], next, tail);

    async Task<HostedTarget?> AdmitHostedPeer(string requestedEventStore, string requestedNamespace)
    {
        var admission = await peerAdmission.Admit(caller.ClientCertificate);
        if (!admission.IsAdmitted)
        {
            logger.HostedPeerRefused(admission.Refusal);
            return null;
        }

        var entry = admission.Policy!.EntryFor(FederationDirection.AcceptorOutbound);
        if (entry is null)
        {
            logger.HostedPeerRefused(FederationAdmissionRefusal.NoPolicy);
            return null;
        }

        // The target is the policy's. A peer may leave it out, or name it, but never address another one.
        var addressesOtherTarget =
            (!string.IsNullOrEmpty(requestedEventStore) && !string.Equals(requestedEventStore, entry.EventStore, StringComparison.Ordinal)) ||
            (!string.IsNullOrEmpty(requestedNamespace) && !string.Equals(requestedNamespace, entry.Namespace, StringComparison.Ordinal));
        if (addressesOtherTarget)
        {
            logger.HostedPeerAddressedOtherTarget();
            return null;
        }

        var grant = new FederationGrant(
            entry.AllPublic,
            entry.EventTypes.Select(_ => new EventTypeId(_)).ToHashSet(),
            entry.Audiences ?? [],
            (entry.ProtectedEventTypes ?? []).Select(_ => new EventTypeId(_)).ToHashSet());
        return new($"subject:{admission.Subject}", entry.EventStore, entry.Namespace, grant);
    }

    async Task<EventTypeDecision> Decide(IEventStoreStorage eventStoreStorage, EventType eventType, IReadOnlyList<FederationGrant> grants)
    {
        var eventTypes = eventStoreStorage.EventTypes;
        if (!await eventTypes.HasFor(eventType.Id, eventType.Generation))
        {
            return EventTypeDecision.NotPermitted;
        }

        var schema = await eventTypes.GetFor(eventType.Id, eventType.Generation);
        var permitting = grants.Where(_ => _.Permits(eventType.Id, schema.Visibility)).ToArray();
        if (permitting.Length == 0)
        {
            return EventTypeDecision.NotPermitted;
        }

        // Protected personal data (PII, encrypted properties) crosses only when a grant lists the event type as one that may carry it.
        // Which event it is, and so which grants cover its audience, is decided per event.
        return new EventTypeDecision(schema.Schema, schema.Schema.HasComplianceMetadata(), permitting);
    }

    FederatedEventBatch Denied(string linkId, string reason, ulong fromSequenceNumber)
    {
        metrics.Denied(linkId);
        logger.PullDenied(reason);
        return Empty(FederatedEventBatchStatus.Denied, string.Empty, fromSequenceNumber, 0);
    }

    sealed record HostedTarget(string LinkId, string EventStore, string Namespace, FederationGrant Grant);

    sealed record EventTypeDecision(JsonSchema? Schema, bool HasProtectedValues, IReadOnlyList<FederationGrant> Grants)
    {
        public static EventTypeDecision NotPermitted { get; } = new(null, false, []);
    }
}
