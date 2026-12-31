// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;

namespace Cratis.Chronicle.Storage.Sql;

/// <summary>
/// Internal class for holding all table names.
/// </summary>
public static class WellKnownTableNames
{
    /// <summary>
    /// The table holding inert projection definition history.
    /// </summary>
    public const string ProjectionDefinitionHistory = "ProjectionDefinitionHistory";

    /// <summary>
    /// The separately stored administrator privileges.
    /// </summary>
    public const string Administrators = "Administrators";

    /// <summary>
    /// The kernel single-writer lease.
    /// </summary>
    public const string SingleWriterLeases = "SingleWriterLeases";

    /// <summary>
    /// The Orleans membership table versions.
    /// </summary>
    public const string MembershipVersions = "MembershipVersions";

    /// <summary>
    /// The Orleans silo membership entries.
    /// </summary>
    public const string MembershipEntries = "MembershipEntries";

    /// <summary>
    /// The table holding retained alert incidents.
    /// </summary>
    public const string AlertIncidents = "AlertIncidents";

    /// <summary>
    /// The table that holds <see cref="EventStore"/>.
    /// </summary>
    public const string EventStores = "EventStores";

    /// <summary>
    /// The table that holds reminders for Orleans grains.
    /// </summary>
    public const string Reminders = "Reminders";

    /// <summary>
    /// The table that holds evens for the event log sequence.
    /// </summary>
    public const string EventLog = "EventLog";

    /// <summary>
    /// The table that holds all namespaces.
    /// </summary>
    public const string Namespaces = "Namespaces";

    /// <summary>
    /// The namespace-local table that fences writes to a namespace incarnation.
    /// </summary>
    public const string NamespaceMarker = NamespaceMarkerRow.TableName;

    /// <summary>
    /// The event-store table that retains namespace lifecycle state across recreation.
    /// </summary>
    public const string NamespaceLifecycles = NamespaceLifecycleRow.TableName;

    /// <summary>
    /// The table that holds events for the system.
    /// </summary>
    public const string System = "System";

    /// <summary>
    /// The table that holds observer state.
    /// </summary>
    public const string Observers = "Observers";

    /// <summary>
    /// The table holding independently paged definition-change rows and terminal inventory.
    /// </summary>
    public const string ObserverDefinitionChangeRows = "ObserverDefinitionChangeRows";

    /// <summary>
    /// The table that holds event sequences.
    /// </summary>
    public const string EventSequences = "EventSequences";

    /// <summary>
    /// The table that holds individual events within event sequences.
    /// </summary>
    public const string EventSequenceEvents = "EventSequenceEvents";

    /// <summary>
    /// The table that holds event sequence mutation heads.
    /// </summary>
    public const string EventSequenceMutationHeads = "EventSequenceMutationHeads";

    /// <summary>
    /// The table that holds completed event sequence mutation history.
    /// </summary>
    public const string EventSequenceMutationHistory = "EventSequenceMutationHistory";

    /// <summary>
    /// The table that holds connected clients state.
    /// </summary>
    public const string ConnectedClients = "ConnectedClients";

    /// <summary>
    /// The table that holds event types.
    /// </summary>
    public const string EventTypes = "EventTypes";

    /// <summary>
    /// The table that holds failed partitions.
    /// </summary>
    public const string FailedPartitions = "FailedPartitions";

    /// <summary>
    /// The table that holds identities.
    /// </summary>
    public const string Identities = "Identities";

    /// <summary>
    /// The table that holds jobs.
    /// </summary>
    public const string Jobs = "Jobs";

    /// <summary>
    /// The table that holds job steps.
    /// </summary>
    public const string JobSteps = "JobSteps";

    /// <summary>
    /// The table that holds failed job steps.
    /// </summary>
    public const string FailedJobSteps = "FailedJobSteps";

    /// <summary>
    /// The table that holds the evidence of job steps having succeeded.
    /// </summary>
    public const string JobStepEvidence = "JobStepEvidence";

    /// <summary>
    /// The table that holds the dispatches of job steps and their outcomes.
    /// </summary>
    public const string JobStepDispatch = "JobStepDispatch";

    /// <summary>
    /// The table that holds the executions job steps were dispatched for.
    /// </summary>
    public const string JobDispatchExecutions = "JobDispatchExecutions";

    /// <summary>
    /// The table that holds recommendations.
    /// </summary>
    public const string Recommendations = "Recommendations";

    /// <summary>
    /// The table that holds the behavior patterns that survived mining.
    /// </summary>
    public const string BehaviorPatterns = "BehaviorPatterns";

    /// <summary>
    /// The table that holds the branch catalog: the rehearsals and branches of a namespace.
    /// </summary>
    public const string Branches = "Branches";

    /// <summary>
    /// The table that holds the tombstones of read model instances rehearsals and branches removed.
    /// </summary>
    public const string BranchTombstones = "BranchTombstones";

    /// <summary>
    /// The table that holds observer definitions.
    /// </summary>
    public const string ObserverDefinitions = "ObserverDefinitions";

    /// <summary>
    /// The table that holds reducer definitions.
    /// </summary>
    public const string ReactorDefinitions = "Reactors";

    /// <summary>
    /// The table that holds reducer definitions.
    /// </summary>
    public const string ReducerDefinitions = "Reducers";

    /// <summary>
    /// The table that holds projection definitions.
    /// </summary>
    public const string ProjectionDefinitions = "Projections";

    /// <summary>
    /// The table that holds the recorded registrant of each projection.
    /// </summary>
    public const string ProjectionRegistrants = "ProjectionRegistrants";

    /// <summary>
    /// The table that holds the definitions of constraints.
    /// </summary>
    public const string Constraints = "Constraints";

    /// <summary>
    /// The table that holds replay contexts.
    /// </summary>
    public const string ReplayContexts = "ReplayContexts";

    /// <summary>
    /// The table that holds replayed read models.
    /// </summary>
    public const string ReplayedReadModels = "ReplayedReadModels";

    /// <summary>
    /// The read-model database table that records atomically committed SQL replay promotions.
    /// </summary>
    public const string ReplayPromotions = "chronicle_replay_promotions";

    /// <summary>
    /// The read-model database table that records committed multi-write sink cycles, so a retry after a lost commit acknowledgment does not apply a cycle twice.
    /// </summary>
    public const string SinkCycleReceipts = "chronicle_sink_cycle_receipts";

    /// <summary>
    /// The read-model database table that records the last event applied to a read model for each partition, so a collapsing projection writes an event exactly once.
    /// </summary>
    public const string SinkAppliedPositions = "chronicle_sink_applied_positions";

    /// <summary>
    /// The table that holds read model definitions.
    /// </summary>
    public const string ReadModelDefinitions = "ReadModelDefinitions";

    /// <summary>
    /// The table that holds users.
    /// </summary>
    public const string Users = "Users";

    /// <summary>
    /// The table that holds OAuth applications.
    /// </summary>
    public const string Applications = "Applications";

    /// <summary>
    /// The table that holds data protection keys.
    /// </summary>
    public const string DataProtectionKeys = "DataProtectionKeys";

    /// <summary>
    /// The table that holds the secrets clients have stored for the kernel to use.
    /// </summary>
    public const string Secrets = "Secrets";

    /// <summary>
    /// The table that holds applied patches.
    /// </summary>
    public const string Patches = "Patches";

    /// <summary>
    /// The table that holds system information.
    /// </summary>
    public const string SystemInformation = "SystemInformation";

    /// <summary>
    /// The table that holds changesets.
    /// </summary>
    public const string Changesets = "Changesets";

    /// <summary>
    /// The table that holds unique constraint indexes.
    /// </summary>
    public const string UniqueConstraintIndexes = "UniqueConstraintIndexes";

    /// <summary>
    /// The table that holds observer key indexes.
    /// </summary>
    public const string ObserverKeyIndexes = "ObserverKeyIndexes";

    /// <summary>
    /// The table that holds sinks.
    /// </summary>
    public const string Sinks = "Sinks";

    /// <summary>
    /// The table that holds event seeding data.
    /// </summary>
    public const string EventSeeds = "EventSeeds";

    /// <summary>
    /// The table that holds projection futures.
    /// </summary>
    public const string ProjectionFutures = "ProjectionFutures";

    /// <summary>
    /// The table that holds event store subscription definitions.
    /// </summary>
    public const string EventStoreSubscriptions = "EventStoreSubscriptions";

    /// <summary>
    /// The table that holds webhook definitions.
    /// </summary>
    public const string WebhookDefinitions = "WebhookDefinitions";

    /// <summary>
    /// The table that holds webhook signing keys.
    /// </summary>
    public const string WebhookSigningKeys = "WebhookSigningKeys";

    /// <summary>
    /// The table that holds external service definitions.
    /// </summary>
    public const string ExternalServiceDefinitions = "ExternalServiceDefinitions";

    /// <summary>
    /// The table that holds registered event source definitions.
    /// </summary>
    public const string EventSourceDefinitions = "EventSourceDefinitions";

    /// <summary>
    /// The table that holds saved event sequence queries.
    /// </summary>
    public const string SequenceQueries = "SequenceQueries";

    /// <summary>
    /// The table that holds the folders saved event sequence queries are filed into.
    /// </summary>
    public const string SequenceQueryFolders = "SequenceQueryFolders";

    /// <summary>
    /// The table that holds captures.
    /// </summary>
    public const string Captures = "Captures";

    /// <summary>
    /// The table that holds capture observations.
    /// </summary>
    public const string CaptureObservations = "CaptureObservations";

    /// <summary>
    /// The table that holds encryption keys for compliance handling.
    /// </summary>
    public const string EncryptionKeys = "EncryptionKeys";

    /// <summary>
    /// The table that holds recorded erasures of encryption keys for compliance handling.
    /// </summary>
    public const string EncryptionKeyErasures = "EncryptionKeyErasures";

    /// <summary>
    /// The table that holds external encryption key fences.
    /// </summary>
    public const string EncryptionKeyExternalFences = "EncryptionKeyExternalFences";

    /// <summary>
    /// The table that holds encryption key fence records.
    /// </summary>
    public const string EncryptionKeyFenceRecords = "EncryptionKeyFenceRecords";

    /// <summary>
    /// The table that holds kernel-internal secrets, apart from subject encryption keys.
    /// </summary>
    public const string InternalSecrets = "InternalSecrets";

    /// <summary>
    /// The table that holds the encryption key identifiers stored before they were compared exactly on SQL Server.
    /// </summary>
    public const string EncryptionKeyIdentifierReviews = "EncryptionKeyIdentifierReviews";

    /// <summary>
    /// The table that holds OAuth tokens.
    /// </summary>
    public const string Tokens = "Tokens";

    /// <summary>
    /// The table that holds OAuth authorizations.
    /// </summary>
    public const string Authorizations = "Authorizations";

    /// <summary>
    /// The table that holds OAuth scopes.
    /// </summary>
    public const string Scopes = "Scopes";

    /// <summary>
    /// The table that holds closed event streams per event sequence.
    /// </summary>
    public const string ClosedStreams = "ClosedStreams";

    /// <summary>
    /// The table that holds in-flight events per observer partition.
    /// </summary>
    public const string InFlightEvents = "InFlightEvents";

    /// <summary>
    /// The table that holds import sessions.
    /// </summary>
    public const string Imports = "Imports";

    /// <summary>
    /// The table that holds the staged chunks of import sessions.
    /// </summary>
    public const string ImportChunks = "ImportChunks";

    /// <summary>
    /// The table that holds handled-event counts per observer, partition and event type.
    /// </summary>
    public const string ObserverHandledCounts = "ObserverHandledCounts";

    /// <summary>
    /// The table that holds durable application and schedule occurrences.
    /// </summary>
    public const string Occurrences = "Occurrences";

    /// <summary>
    /// The table that holds the scheduled appends of a namespace.
    /// </summary>
    public const string ScheduledAppends = "ScheduledAppends";

    /// <summary>
    /// The table that serializes occurrence claims per trigger.
    /// </summary>
    public const string OccurrenceClaimFences = "OccurrenceClaimFences";

    /// <summary>
    /// The table that holds registered schedule definitions.
    /// </summary>
    public const string ScheduleDefinitions = "ScheduleDefinitions";

    /// <summary>
    /// The table that holds versioned schedule cursors.
    /// </summary>
    public const string ScheduleCursors = "ScheduleCursors";

    /// <summary>
    /// The table that holds recorded skipped schedule ranges.
    /// </summary>
    public const string SkippedRanges = "SkippedRanges";

    /// <summary>
    /// The namespace table that holds atomic effect receipts.
    /// </summary>
    public const string EffectReceipts = "EffectReceipts";

    /// <summary>
    /// The table that holds generation initialization receipts.
    /// </summary>
    public const string GenerationInitializationReceipts = "GenerationInitializationReceipts";

    /// <summary>
    /// The table that holds generation initialization blockers.
    /// </summary>
    public const string GenerationInitializationBlockers = "GenerationInitializationBlockers";

    /// <summary>
    /// The table that holds the generation floor.
    /// </summary>
    public const string GenerationFloor = "GenerationFloor";

    /// <summary>
    /// The table that holds the unique-constraint encoding key.
    /// </summary>
    public const string UniqueConstraintEncodingKey = "UniqueConstraintEncodingKey";

    /// <summary>
    /// The table that holds generation floor history.
    /// </summary>
    public const string GenerationFloorHistory = "GenerationFloorHistory";

    /// <summary>
    /// The table that holds accepted registration intents.
    /// </summary>
    public const string RegistrationIntents = "RegistrationIntents";

    /// <summary>
    /// The table that holds the constraint index rebuilds an event store owes.
    /// </summary>
    public const string ConstraintReindexObligations = "ConstraintReindexObligations";

    /// <summary>
    /// The table that holds lifecycle fan-out intents.
    /// </summary>
    public const string LifecycleFanOutIntents = "LifecycleFanOutIntents";

    /// <summary>
    /// The table that holds trigger definitions.
    /// </summary>
    public const string TriggerDefinitions = "TriggerDefinitions";

    /// <summary>
    /// The table that holds event store initialization markers.
    /// </summary>
    public const string EventStoreInitialization = "EventStoreInitialization";

    /// <summary>
    /// The table that holds database name bindings.
    /// </summary>
    public const string DatabaseNames = "DatabaseNames";

    /// <summary>
    /// The table that holds durable proof of namespace database creation.
    /// </summary>
    public const string NamespaceDatabaseCreations = "NamespaceDatabaseCreations";

    /// <summary>
    /// The table that holds patch versions.
    /// </summary>
    public const string PatchVersions = "PatchVersions";

    /// <summary>
    /// The mapped table that holds event types.
    /// </summary>
    public const string EventType = "EventType";
}
