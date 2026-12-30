// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Internal class for holding all collection names.
/// </summary>
public static class WellKnownCollectionNames
{
    /// <summary>
    /// The temporary collection used for startup capability probes.
    /// </summary>
    public const string CapabilityProbe = "chronicle_capability_probe";

    /// <summary>
    /// The reserved prefix for independently owned startup capability probe collections.
    /// </summary>
    public const string CapabilityProbePrefix = CapabilityProbe + "_";

    /// <summary>
    /// The collection holding inert projection definition history.
    /// </summary>
    public const string ProjectionDefinitionHistory = "projection-definition-history";

    /// <summary>
    /// The separately stored administrator privileges.
    /// </summary>
    public const string Administrators = "administrators";

    /// <summary>
    /// The kernel single-writer lease.
    /// </summary>
    public const string SingleWriterLeases = "single-writer-leases";

    /// <summary>
    /// The collection holding retained alert incidents.
    /// </summary>
    public const string AlertIncidents = "alert-incidents";

    /// <summary>
    /// The collection that holds <see cref="EventStore"/>.
    /// </summary>
    public const string EventStores = "event-stores";

    /// <summary>
    /// The collection that holds <see cref="Event"/>.
    /// </summary>
    public const string EventLog = "event-log";

    /// <summary>
    /// The collection that holds all namespaces.
    /// </summary>
    public const string Namespaces = "namespaces";

    /// <summary>The event-store-level lifecycle tombstones; namespace deletion must never remove or expire them.</summary>
    public const string NamespaceLifecycles = "namespace-lifecycles";

    /// <summary>The singleton conflict marker in each physical namespace database.</summary>
    public const string NamespaceMarker = "namespace-incarnation";

    /// <summary>
    /// The collection that holds <see cref="Event"/> for the system.
    /// </summary>
    public const string System = "system";

    /// <summary>
    /// The collection that holds <see cref="Event"/> for the outbox.
    /// </summary>
    public const string Outbox = "outbox";

    /// <summary>
    /// The collection that holds observer state.
    /// </summary>
    public const string Observers = "observers";

    /// <summary>
    /// The collection holding durable definition-change step progress.
    /// </summary>
    public const string ObserverDefinitionChangeProgress = ObserverDefinitionChangeRowFamilies.Progress;

    /// <summary>
    /// The collection holding partition continuation obligations.
    /// </summary>
    public const string ObserverDefinitionChangeContinuations = ObserverDefinitionChangeRowFamilies.Continuations;

    /// <summary>
    /// The collection holding replay restart plans.
    /// </summary>
    public const string ObserverDefinitionChangeRestartPlans = ObserverDefinitionChangeRowFamilies.RestartPlans;

    /// <summary>
    /// The collection holding job inventory and terminal outcomes.
    /// </summary>
    public const string ObserverDefinitionChangeInventory = ObserverDefinitionChangeRowFamilies.Inventory;

    /// <summary>
    /// The collection that holds event sequences.
    /// </summary>
    public const string EventSequences = "event-sequences";

    /// <summary>
    /// The collection that holds event sequence mutation heads.
    /// </summary>
    public const string EventSequenceMutationHeads = "event-sequence-mutation-heads";

    /// <summary>
    /// The collection that holds event sequence mutation history.
    /// </summary>
    public const string EventSequenceMutationHistory = "event-sequence-mutation-history";

    /// <summary>
    /// The collection that holds connected clients state.
    /// </summary>
    public const string ConnectedClients = "connected-clients";

    /// <summary>
    /// The collection that holds event types.
    /// </summary>
    public const string EventTypes = "event-types";

    /// <summary>
    /// The collection that holds failed partitions.
    /// </summary>
    public const string FailedPartitions = "failed-partitions";

    /// <summary>
    /// The collection that holds import sessions.
    /// </summary>
    public const string Imports = "imports";

    /// <summary>
    /// The collection that holds the staged chunks of import sessions.
    /// </summary>
    public const string ImportChunks = "import-chunks";

    /// <summary>
    /// The collection that holds in-flight events being handled by observers.
    /// </summary>
    public const string InFlightEvents = "in-flight-events";

    /// <summary>
    /// The collection that holds per-partition handled-event counts for observers.
    /// </summary>
    public const string ObserverHandledCounts = "observer-handled-counts";

    /// <summary>
    /// The collection that holds identities.
    /// </summary>
    public const string Identities = "identities";

    /// <summary>
    /// The collection that holds jobs.
    /// </summary>
    public const string Jobs = "jobs";

    /// <summary>
    /// The collection that holds job steps.
    /// </summary>
    public const string JobSteps = "job-steps";

    /// <summary>
    /// The collection that holds failed job steps.
    /// </summary>
    public const string FailedJobSteps = "failed-job-steps";

    /// <summary>
    /// The collection that holds job step plans.
    /// </summary>
    public const string JobStepPlans = "job-step-plans";

    /// <summary>
    /// The collection that holds recommendations.
    /// </summary>
    public const string Recommendations = "recommendations";

    /// <summary>
    /// The collection that holds the behavior patterns that survived mining.
    /// </summary>
    public const string BehaviorPatterns = "behavior-patterns";

    /// <summary>
    /// The collection that holds the branch catalog: the rehearsals and branches of a namespace.
    /// </summary>
    public const string Branches = "branches";

    /// <summary>
    /// The collection that holds the tombstones of read model instances rehearsals and branches removed.
    /// </summary>
    public const string BranchTombstones = "branch-tombstones";

    /// <summary>
    /// The collection that holds reactor definitions.
    /// </summary>
    public const string ReactorDefinitions = "reactors";

    /// <summary>
    /// The collection that holds webhook definitions.
    /// </summary>
    public const string WebhookDefinitions = "webhooks";

    /// <summary>
    /// The collection that holds webhook signing keys.
    /// </summary>
    public const string WebhookSigningKeys = "webhook-signing-keys";

    /// <summary>
    /// The collection that holds registered event source definitions.
    /// </summary>
    public const string EventSources = "event-sources";

    /// <summary>
    /// The collection that holds external service definitions.
    /// </summary>
    public const string ExternalServiceDefinitions = "external-services";

    /// <summary>
    /// The collection that holds saved event sequence queries.
    /// </summary>
    public const string SequenceQueries = "sequence-queries";

    /// <summary>
    /// The collection that holds the folders saved event sequence queries are filed into.
    /// </summary>
    public const string SequenceQueryFolders = "sequence-query-folders";

    /// <summary>
    /// The collection that holds captures.
    /// </summary>
    public const string Captures = "captures";

    /// <summary>
    /// The collection that holds capture observations.
    /// </summary>
    public const string CaptureObservations = "capture-observations";

    /// <summary>
    /// The collection that holds event store subscription definitions.
    /// </summary>
    public const string EventStoreSubscriptionDefinitions = "event-store-subscriptions";

    /// <summary>
    /// The collection that holds reducer definitions.
    /// </summary>
    public const string ReducerDefinitions = "reducers";

    /// <summary>
    /// The collection that holds projection definitions.
    /// </summary>
    public const string ProjectionDefinitions = "projections";

    /// <summary>
    /// The collection that holds the recorded registrant of each projection.
    /// </summary>
    public const string ProjectionRegistrants = "projection-registrants";

    /// <summary>
    /// The collection that holds the definitions of constraints.
    /// </summary>
    public const string Constraints = "constraints";

    /// <summary>
    /// The collection that holds replay contexts.
    /// </summary>
    public const string ReplayContexts = "replay-contexts";

    /// <summary>
    /// The collection that holds replayed read models.
    /// </summary>
    public const string ReplayedReadModels = "replayed-read-models";

    /// <summary>
    /// The collection that holds read model definitions.
    /// </summary>
    public const string ReadModelDefinitions = "read-models";

    /// <summary>
    /// The collection that holds event seeding data.
    /// </summary>
    public const string EventSeeds = "seeds";

    /// <summary>
    /// The collection that holds projection futures.
    /// </summary>
    public const string ProjectionFutures = "projection-futures";

    /// <summary>
    /// The collection that holds users.
    /// </summary>
    public const string Users = "users";

    /// <summary>
    /// The collection that holds clients.
    /// </summary>
    public const string Applications = "applications";

    /// <summary>
    /// The collection that holds clients.
    /// </summary>
    public const string Clients = "clients";

    /// <summary>
    /// The collection that holds authorizations.
    /// </summary>
    public const string Authorizations = "authorizations";

    /// <summary>
    /// The collection that holds scopes.
    /// </summary>
    public const string Scopes = "scopes";

    /// <summary>
    /// The collection that holds tokens.
    /// </summary>
    public const string Tokens = "tokens";

    /// <summary>
    /// The collection that holds data protection keys.
    /// </summary>
    public const string DataProtectionKeys = "data-protection-keys";

    /// <summary>
    /// The collection that holds the secrets clients have stored for the kernel to use.
    /// </summary>
    public const string Secrets = "secrets";

    /// <summary>
    /// The collection that holds infrastructure occurrences.
    /// </summary>
    public const string Occurrences = "occurrences";

    /// <summary>
    /// The name of the collection holding the scheduled appends of a namespace.
    /// </summary>
    public const string ScheduledAppends = "scheduled-appends";

    /// <summary>
    /// The collection that holds occurrence claim fences.
    /// </summary>
    public const string OccurrenceClaimFences = "occurrence-claim-fences";

    /// <summary>
    /// The collection that holds schedule definitions.
    /// </summary>
    public const string ScheduleDefinitions = "schedule-definitions";

    /// <summary>
    /// The collection that holds schedule cursors.
    /// </summary>
    public const string ScheduleCursors = "schedule-cursors";

    /// <summary>
    /// The collection that holds skipped schedule ranges.
    /// </summary>
    public const string SkippedRanges = "skipped-ranges";

    /// <summary>
    /// The collection that holds effect receipts.
    /// </summary>
    public const string EffectReceipts = "effect-receipts";

    /// <summary>
    /// The collection that holds encryption keys.
    /// </summary>
    public const string EncryptionKeys = "encryption-keys";

    /// <summary>
    /// The collection that holds internal secrets separately from subject encryption keys.
    /// </summary>
    public const string InternalSecrets = "internal-secrets";

    /// <summary>
    /// The collection that holds encryption key erasures.
    /// </summary>
    public const string EncryptionKeyErasures = "encryption-key-erasures";

    /// <summary>
    /// The collection that holds external encryption key fences.
    /// </summary>
    public const string EncryptionKeyExternalFences = "EncryptionKeyExternalFences";

    /// <summary>
    /// The collection that holds encryption key fence records.
    /// </summary>
    public const string EncryptionKeyFenceRecords = "EncryptionKeyFenceRecords";

    /// <summary>
    /// The collection that holds generation initialization receipts.
    /// </summary>
    public const string GenerationInitialization = "generation-initialization";

    /// <summary>
    /// The collection that holds the registrations the kernel has accepted and applies in the background.
    /// </summary>
    public const string RegistrationIntents = "registration-intents";

    /// <summary>
    /// The collection that holds the constraint index rebuilds an event store owes.
    /// </summary>
    public const string ConstraintReindexObligations = "constraint-reindex-obligations";

    /// <summary>
    /// The collection that holds trigger definitions.
    /// </summary>
    public const string TriggerDefinitions = "trigger-definitions";

    /// <summary>
    /// The collection that holds lifecycle fan-out intents.
    /// </summary>
    public const string LifecycleFanOutIntents = "lifecycle-fan-out-intents";

    /// <summary>
    /// The collection that holds the generation floor.
    /// </summary>
    public const string GenerationFloor = "generation-floor";

    /// <summary>
    /// The collection that holds the unique-constraint encoding key.
    /// </summary>
    public const string UniqueConstraintEncodingKey = "unique-constraint-encoding-key";

    /// <summary>
    /// The collection that holds initialization markers.
    /// </summary>
    public const string Initialization = "initialization";

    /// <summary>
    /// The collection that holds applied patches.
    /// </summary>
    public const string Patches = "patches";

    /// <summary>
    /// The collection that holds system information.
    /// </summary>
    public const string SystemInformation = "system-information";

    /// <summary>
    /// The collection that holds generation fence gates.
    /// </summary>
    public const string FenceGates = "fence-gates";

    /// <summary>
    /// The collection that holds generation fence receipts.
    /// </summary>
    public const string FenceReceipts = "fence-receipts";

    /// <summary>
    /// The collection that holds materialization bindings.
    /// </summary>
    public const string MaterializationBindings = "materialization-bindings";

    /// <summary>
    /// The collection that holds materialization publication receipts.
    /// </summary>
    public const string MaterializationPublicationReceipts = "materialization-publication-receipts";
}
