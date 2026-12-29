// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Holds log messages for <see cref="EventStoreSubscriptionsManager"/>.
/// </summary>
internal static partial class EventStoreSubscriptionsManagerLogging
{
    [LoggerMessage(LogLevel.Information, "Subscribing event store subscription '{SubscriptionId}' in namespace '{Namespace}'")]
    internal static partial void Subscribing(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreSubscriptionId subscriptionId, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Debug, "Event store subscription '{SubscriptionId}' in namespace '{Namespace}' was already subscribed")]
    internal static partial void AlreadySubscribed(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreSubscriptionId subscriptionId, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Information, "Unregistering event store subscription '{SubscriptionId}'")]
    internal static partial void Unregistering(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreSubscriptionId subscriptionId);

    [LoggerMessage(LogLevel.Information, "Unsubscribing event store subscription '{SubscriptionId}' in namespace '{Namespace}'")]
    internal static partial void Unsubscribing(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreSubscriptionId subscriptionId, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Debug, "Skipped unsubscribing event store subscription '{SubscriptionId}' in namespace '{Namespace}' because the observer installation changed")]
    internal static partial void UnsubscribeSkippedBecauseInstallationChanged(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreSubscriptionId subscriptionId, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Debug, "Event store subscription '{SubscriptionId}' in namespace '{Namespace}' was already unsubscribed")]
    internal static partial void AlreadyUnsubscribed(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreSubscriptionId subscriptionId, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Debug, "Event store subscription '{SubscriptionId}' in namespace '{Namespace}' is already active - skipping unnecessary re-subscription")]
    internal static partial void SubscriptionAlreadyActive(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreSubscriptionId subscriptionId, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Information, "Event store subscription '{SubscriptionId}' in namespace '{Namespace}' is active but its event types have changed - re-subscribing")]
    internal static partial void SubscriptionEventTypesChanged(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreSubscriptionId subscriptionId, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Warning, "Event store subscription '{SubscriptionId}' targeting event store '{TargetEventStore}' receives nothing because its source event store '{SourceEventStore}' does not exist. It attaches when the source is created; if the name is misspelled, register the subscription again with the right one")]
    internal static partial void SourceEventStoreMissing(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreSubscriptionId subscriptionId, EventStoreName targetEventStore, EventStoreName sourceEventStore);

    [LoggerMessage(LogLevel.Warning, "Could not reconcile event store subscription '{SubscriptionId}'")]
    internal static partial void SubscriptionReconcileFailed(this ILogger<EventStoreSubscriptionsManager> logger, Exception exception, EventStoreSubscriptionId subscriptionId);

    [LoggerMessage(LogLevel.Warning, "Event store subscription '{SubscriptionId}' could not be refreshed on activation; the subscription reminder retries it")]
    internal static partial void ActivationRefreshFailed(this ILogger<EventStoreSubscriptionsManager> logger, Exception exception, EventStoreSubscriptionId subscriptionId);

    [LoggerMessage(LogLevel.Information, "Reconciling subscriptions targeting event store '{TargetEventStore}' from committed history")]
    internal static partial void UsingCommittedSubscriptions(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreName targetEventStore);

    [LoggerMessage(LogLevel.Information, "Using published definitions for subscriptions targeting event store '{TargetEventStore}' because the release floor is no longer reached")]
    internal static partial void UsingPublishedSubscriptions(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreName targetEventStore);

    [LoggerMessage(LogLevel.Error, "Could not discover subscriptions targeting event store '{TargetEventStore}'; the discovery reminder retries it")]
    internal static partial void DiscoveryFailed(this ILogger<EventStoreSubscriptionsManager> logger, Exception exception, EventStoreName targetEventStore);

    [LoggerMessage(LogLevel.Error, "Could not register the discovery reminder for event store '{TargetEventStore}'; the next activation registers it")]
    internal static partial void DiscoveryReminderNotRegistered(this ILogger<EventStoreSubscriptionsManager> logger, Exception exception, EventStoreName targetEventStore);

    [LoggerMessage(LogLevel.Error, "Error refreshing event store subscription '{SubscriptionId}' in namespace '{Namespace}'")]
    internal static partial void ErrorRefreshingSubscription(this ILogger<EventStoreSubscriptionsManager> logger, Exception exception, EventStoreSubscriptionId subscriptionId, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Debug, "Event store subscription '{SubscriptionId}' is ready to receive events")]
    internal static partial void SubscriptionReadyForUse(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreSubscriptionId subscriptionId);

    [LoggerMessage(LogLevel.Warning, "Event store subscription '{SubscriptionId}' was not registered within {Timeout}")]
    internal static partial void SubscriptionDefinitionNotFoundWithinTimeout(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreSubscriptionId subscriptionId, TimeSpan timeout);

    [LoggerMessage(LogLevel.Warning, "Event store subscription '{SubscriptionId}' did not become ready within {Timeout}")]
    internal static partial void SubscriptionNotReadyWithinTimeout(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreSubscriptionId subscriptionId, TimeSpan timeout);

    [LoggerMessage(LogLevel.Debug, "Source event store '{SourceEventStore}' became available; retrying {SubscriptionCount} pending subscriptions")]
    internal static partial void SourceEventStoreBecameAvailable(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreName sourceEventStore, int subscriptionCount);

    [LoggerMessage(LogLevel.Error, "Error refreshing subscription '{SubscriptionId}' after source event store '{SourceEventStore}' was added")]
    internal static partial void ErrorRefreshingForNewSourceEventStore(this ILogger<EventStoreSubscriptionsManager> logger, Exception exception, EventStoreSubscriptionId subscriptionId, EventStoreName sourceEventStore);

    [LoggerMessage(LogLevel.Debug, "Event store subscription '{SubscriptionId}' health check failed - refreshing subscription")]
    internal static partial void SubscriptionHealthCheckFailed(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreSubscriptionId subscriptionId);

    [LoggerMessage(LogLevel.Error, "Error processing subscription reminder for subscription")]
    internal static partial void ErrorProcessingSubscriptionReminder(this ILogger<EventStoreSubscriptionsManager> logger, Exception exception, EventStoreSubscriptionId subscriptionId);

    [LoggerMessage(LogLevel.Debug, "Event store subscription '{SubscriptionId}' does not observe namespace '{Namespace}' because the source event store does not have it; it is attached when the source adds it")]
    internal static partial void NamespaceMissingInSource(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreSubscriptionId subscriptionId, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Error, "Error telling the subscriptions of event store '{TargetEventStore}' that source event store '{SourceEventStore}' added a namespace; the subscription reminder attaches it")]
    internal static partial void ErrorNotifyingOfSourceNamespace(this ILogger<EventStoreSubscriptionsManager> logger, Exception exception, EventStoreName targetEventStore, EventStoreName sourceEventStore);

    [LoggerMessage(LogLevel.Error, "Error unsubscribing the observer of namespace '{Namespace}' that subscription '{SubscriptionId}' does not observe; it is retried by the next reminder")]
    internal static partial void ErrorRevokingNamespace(this ILogger<EventStoreSubscriptionsManager> logger, Exception exception, EventStoreSubscriptionId subscriptionId, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Warning, "Removed event store subscription '{SubscriptionId}' because committed history has no live registration for it. Register it again if it is still needed")]
    internal static partial void RemovedSubscriptionWithoutRegistration(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreSubscriptionId subscriptionId);

    [LoggerMessage(LogLevel.Warning, "Event store subscription '{SubscriptionId}' targeting event store '{TargetEventStore}' went back to its committed registration because committed history does not hold the change that was published. Subscribe again if the change is still needed")]
    internal static partial void RevertedUncommittedSubscriptionChange(this ILogger<EventStoreSubscriptionsManager> logger, EventStoreSubscriptionId subscriptionId, EventStoreName targetEventStore);
}
