// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle;

/// <summary>
/// Defines the well-known gRPC service names used with the <see cref="Grpc.BelongsToAttribute"/>.
/// </summary>
public static class WellKnownServices
{
    /// <summary>
    /// Durable application occurrences and effect receipts.
    /// </summary>
    public const string Occurrences = "Occurrences";

    /// <summary>
    /// The name of the scoped alert incident query service.
    /// </summary>
    public const string Alerts = "Alerts";

    /// <summary>
    /// The name of the Users security service.
    /// </summary>
    public const string Users = "Users";

    /// <summary>
    /// The name of the administrator management service.
    /// </summary>
    public const string Administrators = "Administrators";

    /// <summary>
    /// The name of the Applications security service.
    /// </summary>
    public const string Applications = "Applications";

    /// <summary>
    /// The name of the Jobs service.
    /// </summary>
    public const string Jobs = "Jobs";

    /// <summary>
    /// The service for explicit constraint index recovery.
    /// </summary>
    public const string ConstraintIndexes = "ConstraintIndexes";

    /// <summary>
    /// The name of the Observers service.
    /// </summary>
    public const string Observers = "Observers";

    /// <summary>
    /// The service for reading the measured progress of an observer.
    /// </summary>
    public const string ObserverProgress = "ObserverProgress";

    /// <summary>
    /// The name of the Namespaces service.
    /// </summary>
    public const string Namespaces = "Namespaces";

    /// <summary>
    /// The name of the EventStores service.
    /// </summary>
    public const string EventStores = "EventStores";

    /// <summary>
    /// The name of the Identities service.
    /// </summary>
    public const string Identities = "Identities";

    /// <summary>
    /// The name of the Recommendations service.
    /// </summary>
    public const string Recommendations = "Recommendations";

    /// <summary>
    /// The service holding the behavior patterns mined from an event store's history.
    /// </summary>
    public const string Patterns = "Patterns";

    /// <summary>
    /// The name of the EventSeeding service.
    /// </summary>
    public const string EventSeeding = "EventSeeding";

    /// <summary>
    /// The name of the ExternalServices service.
    /// </summary>
    public const string ExternalServices = "ExternalServices";

    /// <summary>
    /// The name of the Secrets service.
    /// </summary>
    public const string Secrets = "Secrets";

    /// <summary>
    /// The name of the Captures service.
    /// </summary>
    public const string Captures = "Captures";

    /// <summary>
    /// The name of the EventTypes service.
    /// </summary>
    public const string EventTypes = "EventTypes";

    /// <summary>
    /// The name of the Webhooks service.
    /// </summary>
    public const string Webhooks = "Webhooks";

    /// <summary>
    /// The name of the ReadModelExplorer service - reading a read model instance and the history behind it.
    /// </summary>
    public const string ReadModelExplorer = "ReadModelExplorer";

    /// <summary>
    /// The name of the structured composite-key read service.
    /// </summary>
    public const string ReadModelLookups = "ReadModelLookups";

    /// <summary>
    /// The name of the ProjectionEditor service - the projection-editing surface the Workbench drives.
    /// </summary>
    /// <remarks>
    /// Deliberately distinct from the client-facing <c language="csharp">IProjections</c> contract, which stays hand-written for the
    /// registration and preview operations the client SDK calls. Only the code-generation operations, which no
    /// client SDK uses, moved onto the generated path.
    /// </remarks>
    public const string ProjectionEditor = "ProjectionEditor";

    /// <summary>
    /// The name of the EventSequences service.
    /// </summary>
    public const string EventSequences = "EventSequences";

    /// <summary>
    /// The name of the service exposing <c language="csharp">[KeyedBy&lt;TKey&gt;]</c> grain queries for event sequences.
    /// </summary>
    /// <remarks>
    /// Deliberately distinct from <see cref="EventSequences"/> - both live in the same generated
    /// <c language="csharp">Contracts/EventSequences</c> folder (the grain interface's own C# namespace), and sharing a service name
    /// would generate the same file the hand-written <c language="csharp">Contracts.EventSequences.IEventSequences</c> contract still
    /// occupies. See PLAN2.md's "near-miss" section.
    /// </remarks>
    public const string EventSequenceQueries = "EventSequenceQueries";

    /// <summary>
    /// The paged failed partition summary service, separate from the existing full-detail service.
    /// </summary>
    public const string FailedPartitionSummaries = "FailedPartitionSummaries";

    /// <summary>
    /// The statistics service.
    /// </summary>
    public const string Statistics = "Statistics";

    /// <summary>
    /// The name of the EventSources service, holding the registered event source definitions.
    /// </summary>
    public const string EventSources = "EventSources";

    /// <summary>
    /// The name of the Imports service, holding bulk event import sessions.
    /// </summary>
    public const string Imports = "Imports";

    /// <summary>
    /// The name of the Branches service, holding the rehearsals and branches of a namespace.
    /// </summary>
    public const string Branches = "Branches";

    /// <summary>
    /// The administrative federation service: peer bindings, producer grants and link state.
    /// </summary>
    public const string Federation = "Federation";

    /// <summary>
    /// The narrow service served on the dedicated federation listener that peers pull events from.
    /// </summary>
    public const string FederationPull = "FederationPull";

    /// <summary>
    /// The service for diagnosing what the kernel is busy with.
    /// </summary>
    public const string Diagnostics = "Diagnostics";

    /// <summary>
    /// The service for recording or withdrawing one owner's contribution to an implicit event store subscription.
    /// </summary>
    public const string EventStoreSubscriptionContributions = "EventStoreSubscriptionContributions";
}
