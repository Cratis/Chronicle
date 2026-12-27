// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Clients;

/// <summary>
/// Identifies optional kernel behaviors advertised during connection.
/// </summary>
public static class KernelCapabilities
{
    /// <summary>
    /// The kernel accepts precise schemas for defaulted event properties without changing their generation.
    /// </summary>
    public const string PreciseEventTypeSchemas = "precise-event-type-schemas";

    /// <summary>
    /// The kernel accepts event-driven closing and reopening constraint definitions.
    /// </summary>
    public const string ClosesStreamConstraints = "closes-stream-constraints";

    /// <summary>
    /// The kernel atomically records occurrence effects and their opaque responses with event batches.
    /// </summary>
    public const string EffectReceipts = "effect-receipts";

    /// <summary>
    /// The kernel records and delivers application occurrences under durable fenced leases.
    /// </summary>
    public const string Occurrences = "occurrences";

    /// <summary>
    /// The kernel accepts bulk event imports through resumable, chunked import sessions.
    /// </summary>
    public const string Imports = "imports";

    /// <summary>
    /// The kernel keeps rehearsals and branches: registering rehearsals, and starting, renewing and discarding branches.
    /// </summary>
    public const string Branches = "branches";

    /// <summary>
    /// The kernel validates several ordered guards for the same event source atomically.
    /// </summary>
    public const string ConcurrencyScopeConjunctions = "concurrency-scope-conjunctions";

    /// <summary>
    /// The kernel settles keyed appends against durable idempotency identities through the AppendOnce and AppendManyOnce operations.
    /// </summary>
    public const string IdempotentAppends = "idempotent-appends";

    /// <summary>
    /// While a keyed batch still has events to write, the kernel validates guard-only concurrency scopes for sources the batch does not write.
    /// It re-checks scopes for sources whose batch events are all durable from their highest durable event in the batch,
    /// retaining the submitted expectation if it is higher. A fully settled replay skips concurrency checks.
    /// </summary>
    public const string KeyedAppendGuards = "keyed-append-guards";

    /// <summary>
    /// The kernel stores events to append at a due time, replaceable and cancellable by key, through the ScheduleAppend and CancelScheduledAppend operations.
    /// </summary>
    public const string ScheduledAppends = "scheduled-appends";

    /// <summary>
    /// The kernel commits scheduled appends together with the events of an AppendMany, so both exist or neither does.
    /// </summary>
    public const string AppendWithSchedules = "append-with-schedules";

    /// <summary>
    /// The kernel supports structured composite-key reads of materialized read models.
    /// </summary>
    public const string CompositeKeyLookups = "composite-key-lookups";

    /// <summary>
    /// The kernel serves every reactor and reducer of a connection over one stream, with the registrations of many observers in one write.
    /// </summary>
    public const string MultiplexedObservation = "multiplexed-observation";

    /// <summary>
    /// The kernel serves the RemoveNamespaceIncarnation operation, which removes a namespace only when its current incarnation
    /// is the expected one. This is for discovery; a kernel without it answers that operation as unimplemented and removes nothing.
    /// </summary>
    public const string NamespaceRemovalIncarnations = "namespace-removal-incarnations";

    /// <summary>
    /// The kernel issues registration revisions and supports conditional withdrawal of event store subscriptions.
    /// </summary>
    public const string EventStoreSubscriptionWithdrawal = "event-store-subscription-withdrawal";

    /// <summary>
    /// The kernel supports bounded and paged read model snapshot queries.
    /// </summary>
    public const string BoundedReadModelSnapshots = "bounded-read-model-snapshots";

    /// <summary>
    /// The kernel serves the event store subscription contribution operations, which let each owner contribute and withdraw the event types it needs
    /// without overwriting another owner's. A kernel without it answers them as unimplemented. While a cluster still runs silos that do not fold
    /// contributions, the operations are refused as not yet available, so a client falls back to registering the subscription directly.
    /// </summary>
    public const string EventStoreSubscriptionContributions = "event-store-subscription-contributions";

    /// <summary>
    /// The kernel can fold the supported hierarchical projections for a decision read, including nested clears.
    /// This describes only the silo that answered. Another silo can perform the fold, so upgrade every silo before relying on it.
    /// </summary>
    public const string HierarchicalDecisionReads = "hierarchical-decision-reads";

    /// <summary>
    /// The kernel can store the times of day of a read model as text. A kernel without it ignores the choice and stores them as dates.
    /// This describes only the silo that answered. While the cluster still runs silos without it, registering such a read model is refused.
    /// </summary>
    public const string TimesOfDayAsText = "times-of-day-as-text";
}
