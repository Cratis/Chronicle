// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Diagnostics;

/// <summary>
/// The shared attribute keys, used by metrics and spans.
/// </summary>
public static class WellKnownTelemetryAttributes
{
    /// <summary>The operation that opened a storage read cursor.</summary>
    public const string StorageReadOperation = "cratis.chronicle.storage.read.operation";

    /// <summary>The kind of storage provider.</summary>
    public const string StorageKind = "cratis.chronicle.storage.kind";

    /// <summary>The operation that produced an unpaged event reply.</summary>
    public const string EventSequenceReadOperation = "cratis.chronicle.event_sequence.read.operation";

    /// <summary>The correlation identifier of the operation.</summary>
    public const string CorrelationId = "cratis.correlation_id";

    /// <summary>The name of the event store.</summary>
    public const string EventStoreName = "cratis.event_store.name";

    /// <summary>The name of the event store namespace.</summary>
    public const string EventStoreNamespace = "cratis.event_store.namespace";

    /// <summary>The tenant identifier.</summary>
    public const string TenantId = "cratis.tenant.id";

    /// <summary>The identifier of the event sequence.</summary>
    public const string EventSequenceId = "cratis.event_sequence.id";

    /// <summary>The sequence number of an event in an event sequence.</summary>
    public const string EventSequenceNumber = "cratis.event_sequence.number";

    /// <summary>The identifier of the event type.</summary>
    public const string EventTypeId = "cratis.event_type.id";

    /// <summary>The generation of the event type.</summary>
    public const string EventTypeGeneration = "cratis.event_type.generation";

    /// <summary>The type of the event source.</summary>
    public const string EventSourceType = "cratis.event_source.type";

    /// <summary>The identifier of the event source, exposed according to the identifier exposure configuration.</summary>
    public const string EventSourceId = "cratis.event_source.id";

    /// <summary>The number of events.</summary>
    public const string EventCount = "cratis.event.count";

    /// <summary>The identifier of the observer.</summary>
    public const string ObserverId = "cratis.observer.id";

    /// <summary>The type of the observer.</summary>
    public const string ObserverType = "cratis.observer.type";

    /// <summary>The outcome of a call to an observer subscriber.</summary>
    public const string ObserverSubscriberCallOutcome = "cratis.chronicle.observer.subscriber_call.outcome";

    /// <summary>The registration kind.</summary>
    public const string RegistrationKind = "cratis.chronicle.registration.kind";

    /// <summary>The registration outcome.</summary>
    public const string RegistrationOutcome = "cratis.chronicle.registration.outcome";

    /// <summary>Whether the operation is part of a replay.</summary>
    public const string Replay = "cratis.replay";

    /// <summary>The retry attempt number.</summary>
    public const string RetryAttempt = "cratis.retry.attempt";

    /// <summary>The identifier of the client connection.</summary>
    public const string ConnectionId = "cratis.chronicle.connection.id";

    /// <summary>The identifier of an appended events queue.</summary>
    public const string AppendedEventsQueueId = "cratis.chronicle.appended_events_queue.id";

    /// <summary>The way a durable subscription and the live subscriptions of a queue disagreed.</summary>
    public const string DurableSubscriptionDisagreement = "cratis.chronicle.observer.durable_subscription_disagreement";

    /// <summary>The way the silo-local routing table and the subscriptions of a queue disagreed on a dispatched batch.</summary>
    public const string ShadowRoutingDisagreement = "cratis.chronicle.observer.shadow_routing_disagreement";

    /// <summary>The reason an observer was spilled to catch-up.</summary>
    public const string ObserverSpillReason = "cratis.chronicle.observer.spill_reason";

    /// <summary>What woke a dormant observer: an appended event, the safety net or a sweep.</summary>
    public const string ObserverWakeCause = "cratis.chronicle.observer.wake_cause";

    /// <summary>What the safety net found when it looked at a dormant observer: up to date, behind, not comparable, or due for the unconditional wake.</summary>
    public const string ObserverSafetyNetOutcome = "cratis.chronicle.observer.safety_net_outcome";

    /// <summary>How a woken observer found its way back to its cursor: resumed from it, fell back to catch-up or found its client gone.</summary>
    public const string ObserverResumeOutcome = "cratis.chronicle.observer.resume_outcome";

    /// <summary>Why a catch-up was deferred: the observer has no connected client, or too many catch-up jobs are running.</summary>
    public const string ObserverCatchUpDeferralReason = "cratis.chronicle.observer.catch_up_deferral_reason";

    /// <summary>The trigger for an observer state snapshot save.</summary>
    public const string ObserverStateWriteCause = "cratis.chronicle.observer.state_write_cause";

    /// <summary>The kind of direct update to MongoDB observer state.</summary>
    public const string ObserverStateWriteKind = "cratis.chronicle.observer.state_write_kind";

    /// <summary>The kind of claim divergence.</summary>
    public const string ObserverClaimDivergence = "cratis.chronicle.observer.claim_divergence";

    /// <summary>The condition of an alert.</summary>
    public const string AlertCondition = "cratis.chronicle.alert.condition";

    /// <summary>The severity of an alert.</summary>
    public const string AlertSeverity = "cratis.chronicle.alert.severity";

    /// <summary>The result state of an abandoned delivery.</summary>
    public const string AbandonedDeliveryResultState = "cratis.chronicle.abandoned_delivery.result_state";

    /// <summary>The authority of a webhook target.</summary>
    public const string WebhookAuthority = "cratis.chronicle.webhook.authority";

    /// <summary>The SQL provider.</summary>
    public const string SqlProvider = "cratis.chronicle.sql.provider";

    /// <summary>The outcome of a schema lock wait.</summary>
    public const string SqlSchemaLockOutcome = "cratis.chronicle.sql.schema_lock.outcome";

    /// <summary>The name of a live query.</summary>
    public const string SqlLiveQueryName = "cratis.chronicle.sql.live_query.name";

    /// <summary>The kind of a live query failure.</summary>
    public const string SqlLiveQueryFailureKind = "cratis.chronicle.sql.live_query.failure_kind";

    /// <summary>The operation of an upsert.</summary>
    public const string SqlUpsertOperation = "cratis.chronicle.sql.upsert.operation";

    /// <summary>The running state of an observer, in lowercase. Distinct from the running-state metric's name.</summary>
    public const string ObserverState = "cratis.chronicle.observer.state";

    /// <summary>The type of a job, in lowercase.</summary>
    public const string JobType = "cratis.chronicle.job.type";

    /// <summary>The name of the grain interface calls are made to.</summary>
    public const string GrainType = "cratis.chronicle.grain.type";

    /// <summary>The method called on a grain.</summary>
    public const string GrainMethod = "cratis.chronicle.grain.method";

    /// <summary>The calling grain type, or the value "service" for a call from outside a grain.</summary>
    public const string GrainCaller = "cratis.chronicle.grain.caller";

    /// <summary>The name of a completed startup phase.</summary>
    public const string StartupPhase = "cratis.chronicle.startup.phase";

    /// <summary>The outcome of a background startup unit.</summary>
    public const string StartupBackgroundOutcome = "cratis.chronicle.startup.background.outcome";

    /// <summary>The kernel build version, without build metadata.</summary>
    public const string BuildVersion = "cratis.chronicle.build.version";

    /// <summary>The commit stamped on the kernel build.</summary>
    public const string BuildCommit = "cratis.chronicle.build.commit";
}
