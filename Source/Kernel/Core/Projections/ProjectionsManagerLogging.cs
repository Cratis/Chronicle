// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Holds log messages for <see cref="ProjectionsManager"/>.
/// </summary>
internal static partial class ProjectionsManagerLogging
{
    [LoggerMessage(LogLevel.Warning, "Failed ensuring projection subscriptions in namespace '{Namespace}'. Reconciliation will retry")]
    internal static partial void FailedEnsuringSubscriptionsInNamespace(this ILogger<ProjectionsManager> logger, Exception exception, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Error, "Projection '{Identifier}' is not subscribed in namespace '{Namespace}'. Reconciliation will retry")]
    internal static partial void SubscriptionNotEstablished(this ILogger<ProjectionsManager> logger, ProjectionId identifier, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Debug, "Setting definition for projection '{Identifier}'")]
    internal static partial void SettingDefinition(this ILogger<ProjectionsManager> logger, ProjectionId identifier);

    [LoggerMessage(LogLevel.Debug, "Subscribing projection '{Identifier}' in namespace '{Namespace}'")]
    internal static partial void Subscribing(this ILogger<ProjectionsManager> logger, ProjectionId identifier, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Trace, "Subscribing projection '{Identifier}' with {Count} event types: {EventTypes}")]
    internal static partial void SubscribingWithEventTypes(this ILogger<ProjectionsManager> logger, ProjectionId identifier, int count, string eventTypes);

    [LoggerMessage(LogLevel.Warning, "Read model definition '{ReadModel}' not found for projection '{Identifier}'")]
    internal static partial void MissingReadModelDefinitionForProjection(this ILogger<ProjectionsManager> logger, ProjectionId identifier, ReadModelIdentifier readModel);

    [LoggerMessage(LogLevel.Warning, "Projection '{Identifier}' has no declaration because it uses a setting the declaration language cannot express")]
    internal static partial void DeclarationNotExpressible(this ILogger<ProjectionsManager> logger, ProjectionId identifier, Exception exception);

    [LoggerMessage(LogLevel.Debug, "All projection definitions in the registration are identical to the registered ones - skipping registration work")]
    internal static partial void AllDefinitionsUnchanged(this ILogger<ProjectionsManager> logger);

    [LoggerMessage(LogLevel.Information, "Recorded a new software version on {Count} projection definition(s) that are otherwise identical to the registered ones - no engine registration or subscription was needed")]
    internal static partial void RecordedVersionWithoutRegistering(this ILogger<ProjectionsManager> logger, int count);

    [LoggerMessage(LogLevel.Information, "Registered projections for event store {EventStore} from '{Registrant}': {Definitions} submitted, {Changed} changed, {Skipped} subscriptions left to the background repair. Took {TotalMs:F0} ms (detecting changes {DetectingMs:F0}, engine {EngineMs:F0}, subscribing {SubscribingMs:F0}, retiring {RetiringMs:F0})")]
    internal static partial void RegistrationTimings(this ILogger<ProjectionsManager> logger, EventStoreName eventStore, string registrant, int definitions, int changed, int skipped, double totalMs, double detectingMs, double engineMs, double subscribingMs, double retiringMs);

    [LoggerMessage(LogLevel.Information, "Skipping a repeat of the registration of {Definitions} projections for event store {EventStore} from '{Registrant}': an identical one has just completed")]
    internal static partial void SkippingRepeatedRegistration(this ILogger<ProjectionsManager> logger, EventStoreName eventStore, string registrant, int definitions);

    [LoggerMessage(LogLevel.Information, "Skipping the registration of {Definitions} projections for event store {EventStore} from '{Registrant}': every caller waiting for it has left")]
    internal static partial void SkippingAbandonedRegistration(this ILogger<ProjectionsManager> logger, EventStoreName eventStore, string registrant, int definitions);

    [LoggerMessage(LogLevel.Debug, "Joining the identical registration already in flight for event store {EventStore} from '{Registrant}'")]
    internal static partial void JoiningRegistrationInFlight(this ILogger<ProjectionsManager> logger, EventStoreName eventStore, string registrant);

    [LoggerMessage(LogLevel.Information, "Registration for event store {EventStore} changes: {Definitions}")]
    internal static partial void ChangedDefinitions(this ILogger<ProjectionsManager> logger, EventStoreName eventStore, string definitions);

    [LoggerMessage(LogLevel.Debug, "Registering {Count} changed projection definitions")]
    internal static partial void RegisteringChangedDefinitions(this ILogger<ProjectionsManager> logger, int count);

    [LoggerMessage(LogLevel.Information, "Subscribing {Count} registered projection(s) this activation has not managed to subscribe yet - their definitions were already stored, so nothing else would have looked again")]
    internal static partial void ResubscribingProjectionsThatAreNotSubscribed(this ILogger<ProjectionsManager> logger, int count);

    [LoggerMessage(LogLevel.Error, "The projection engine rejected the definition for projection '{Identifier}' - its previously registered definition remains in effect and registration will be retried on the next registration")]
    internal static partial void FailedRegisteringProjectionWithEngine(this ILogger<ProjectionsManager> logger, Exception ex, ProjectionId identifier);

    [LoggerMessage(LogLevel.Error, "Failed setting the definition or subscribing the observer for projection '{Identifier}'")]
    internal static partial void FailedSettingDefinitionAndSubscribing(this ILogger<ProjectionsManager> logger, Exception ex, ProjectionId identifier);

    [LoggerMessage(LogLevel.Information, "Retiring projection '{Identifier}' - it is no longer registered by its owner. Its observer is unsubscribed and its definition removed; its sink container is left untouched")]
    internal static partial void RetiringProjection(this ILogger<ProjectionsManager> logger, ProjectionId identifier);

    [LoggerMessage(LogLevel.Information, "Retired projection '{Identifier}' wrote to container '{ContainerName}' which projection '{SuccessorIdentifier}' also targets - recommending a replay of the successor to rebuild the container")]
    internal static partial void RetiredProjectionSharedContainer(this ILogger<ProjectionsManager> logger, ProjectionId identifier, ReadModelContainerName containerName, ProjectionId successorIdentifier);

    [LoggerMessage(LogLevel.Warning, "Failed retiring projection '{Identifier}' - it remains registered and retirement will be retried on the next full registration")]
    internal static partial void FailedRetiringProjection(this ILogger<ProjectionsManager> logger, Exception ex, ProjectionId identifier);

    [LoggerMessage(LogLevel.Warning, "Ignoring kernel projection '{Identifier}' with scope '{Scope}' in event store '{EventStore}' - global kernel materialization is restricted until projection generations provide ownership")]
    internal static partial void IgnoringGlobalKernelRegistration(this ILogger<ProjectionsManager> logger, EventStoreName eventStore, ProjectionId identifier, ProjectionScope scope);

    [LoggerMessage(LogLevel.Warning, "Ignoring the registration of projection '{Identifier}' from client version {IncomingVersion}, since it is older than version {StoredVersion} it was last registered with. The stored definition is kept")]
    internal static partial void IgnoringOlderRegistration(this ILogger<ProjectionsManager> logger, ProjectionId identifier, string incomingVersion, string storedVersion);

    [LoggerMessage(LogLevel.Warning, "Could not recommend looking at {Count} ignored projection registration(s) in event store {EventStore}; the registration itself is not affected")]
    internal static partial void FailedToRecommendIgnoredRegistrations(this ILogger<ProjectionsManager> logger, Exception exception, EventStoreName eventStore, int count);

    [LoggerMessage(LogLevel.Warning, "The full set of projections for owner '{Owner}' registered by client version {IncomingVersion} is older than what is stored - not retiring any projections")]
    internal static partial void NotRetiringForOlderRegistration(this ILogger<ProjectionsManager> logger, ProjectionOwner owner, string incomingVersion);

    [LoggerMessage(LogLevel.Warning, "{Count} projection observer(s) in event store {EventStore} namespace {Namespace} were disconnected, with nothing to explain it; subscribing them again")]
    internal static partial void SubscribingDisconnectedProjections(this ILogger<ProjectionsManager> logger, int count, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Warning, "Could not look for disconnected projection observers in event store {EventStore}; the next pass looks again")]
    internal static partial void FailedLookingForDisconnectedProjections(this ILogger<ProjectionsManager> logger, Exception exception, EventStoreName eventStore);

    [LoggerMessage(LogLevel.Information, "Silos {Silos} left the cluster; reconciling every projection subscription in event store {EventStore}")]
    internal static partial void SilosLeftReconcilingSubscriptions(this ILogger<ProjectionsManager> logger, IEnumerable<string> silos, EventStoreName eventStore);

    [LoggerMessage(LogLevel.Warning, "Read model '{ReadModel}' in event store '{EventStore}' keeps times of day as text and has a join that looks documents up by '{Property}', which is not the first property of any index. Every event of the join reads the whole container. Declare an index on '{Property}'")]
    internal static partial void JoinReadsWholeContainer(this ILogger<ProjectionsManager> logger, EventStoreName eventStore, ReadModelIdentifier readModel, string property);
}
