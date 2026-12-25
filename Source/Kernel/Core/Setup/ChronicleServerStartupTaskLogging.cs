// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Microsoft.Extensions.Logging;

namespace Orleans.Hosting;

/// <summary>
/// Holds log messages for <see cref="ChronicleServerStartupTask"/>.
/// </summary>
internal static partial class ChronicleServerStartupTaskLogging
{
    [LoggerMessage(LogLevel.Information, "Pruned {Count} orphaned recommendation(s) for event store '{EventStore}' namespace '{Namespace}'")]
    internal static partial void PrunedOrphanedRecommendations(this ILogger<ChronicleServerStartupTask> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, int count);

    [LoggerMessage(LogLevel.Warning, "Failed to prune orphaned recommendations for event store '{EventStore}' namespace '{Namespace}'")]
    internal static partial void PruningOrphanedRecommendationsFailed(this ILogger<ChronicleServerStartupTask> logger, Exception exception, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Error, "Kernel projection registration for event store '{EventStore}' exhausted {MaxAttempts} startup attempts. The silo will start and keep retrying in the background; registration health stays degraded until it succeeds.")]
    internal static partial void DeferringKernelProjectionRegistration(this ILogger<ChronicleServerStartupTask> logger, EventStoreName eventStore, int maxAttempts);

    [LoggerMessage(LogLevel.Warning, "Failed rehydrating occurrences for {EventStore}/{Namespace}. Startup will continue; existing queue reminders can wake the work later")]
    internal static partial void FailedRehydratingOccurrences(this ILogger<ChronicleServerStartupTask> logger, Exception exception, EventStoreName eventStore, EventStoreNamespaceName? @namespace);

    [LoggerMessage(LogLevel.Warning, "Failed subscribing pattern capture for event store {EventStore} in namespace {Namespace}. Startup will continue; the event log will reconcile the subscription when active")]
    internal static partial void FailedSubscribingPatternCapture(this ILogger<ChronicleServerStartupTask> logger, Exception exception, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Warning, "Failed waking pending scheduled appends for event store {EventStore} in namespace {Namespace}. Startup will continue; their reminder retries the delivery")]
    internal static partial void FailedWakingScheduledAppends(this ILogger<ChronicleServerStartupTask> logger, Exception exception, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Warning, "Cannot bootstrap alerts for legacy observer '{ObserverId}' in '{EventStore}/{Namespace}': its shared definition is missing and the observed event sequence is unknown. Restore the definition or manage the observer using its original event-sequence key")]
    internal static partial void CannotBootstrapObserverAlerts(this ILogger<ChronicleServerStartupTask> logger, ObserverId observerId, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Warning, "Skipping persisted projection definition '{Identifier}' during startup because the current engine rejected it. Chronicle will continue starting so a client can re-register the projection with its current definition")]
    internal static partial void FailedRegisteringPersistedProjectionDefinition(this ILogger<ChronicleServerStartupTask> logger, Exception exception, ProjectionId identifier);

    [LoggerMessage(LogLevel.Warning, "Startup step '{Step}' failed on attempt {Attempt} of {MaxAttempts} - retrying in {Delay}. A cluster that is still forming, or storage under contention, fails calls for a while, which is not a failure of the step itself")]
    internal static partial void RetryingStartupStep(this ILogger<ChronicleServerStartupTask> logger, Exception exception, string step, int attempt, int maxAttempts, TimeSpan delay);

    [LoggerMessage(LogLevel.Error, "Startup step '{Step}' still did not complete after {MaxAttempts} attempts. The silo stays running and not ready, and tries the step again in {Delay} (round {Round} of {MaxRounds}). The calls did not reach a silo the cluster reports as active, or storage did not answer")]
    internal static partial void StartupStepStillFailing(this ILogger<ChronicleServerStartupTask> logger, Exception exception, string step, int maxAttempts, TimeSpan delay, int round, int maxRounds);

    [LoggerMessage(LogLevel.Warning, "Startup step '{Step}' timed out calling this silo itself ({Silo}), which is busy catching up - no sibling is involved. The silo stays running and not ready, and tries again in {Delay} (wait {Waits}, waiting {Waited} so far); this does not count as a failed attempt")]
    internal static partial void StartupStepWaitingForThisSilo(this ILogger<ChronicleServerStartupTask> logger, Exception? exception, string step, string silo, TimeSpan delay, int waits, TimeSpan waited);

    [LoggerMessage(LogLevel.Error, "Startup step '{Step}' is still timing out calling this silo itself ({Silo}) after {Waits} waits ({Waited}). The silo keeps running and not ready rather than restarting into the same backlog, and tries again in {Delay}. A silo that never catches up is either kept saturated or holds a grain that never answers (deadlock, storage hang)")]
    internal static partial void StartupStepStillWaitingForThisSilo(this ILogger<ChronicleServerStartupTask> logger, Exception? exception, string step, string silo, TimeSpan delay, int waits, TimeSpan waited);

    [LoggerMessage(LogLevel.Warning, "Startup step '{Step}' timed out calling sibling silo {Silo}, which the cluster reports as active and is therefore busy rather than gone. This silo stays running and not ready, and tries again in {Delay} (wait {Waits}, waiting {Waited} so far); this does not count as a failed attempt")]
    internal static partial void StartupStepWaitingForBusySibling(this ILogger<ChronicleServerStartupTask> logger, Exception? exception, string step, string silo, TimeSpan delay, int waits, TimeSpan waited);

    [LoggerMessage(LogLevel.Error, "Startup step '{Step}' is still timing out calling sibling silo {Silo}, which the cluster reports as active, after {Waits} waits ({Waited}). This silo keeps running and not ready rather than restarting and moving more work onto the busy sibling, and tries again in {Delay}. A sibling that never catches up is either kept saturated or holds a grain that never answers (deadlock, storage hang)")]
    internal static partial void StartupStepStillWaitingForBusySibling(this ILogger<ChronicleServerStartupTask> logger, Exception? exception, string step, string silo, TimeSpan delay, int waits, TimeSpan waited);

    [LoggerMessage(LogLevel.Critical, "Startup step '{Step}' gave up waiting for silo {Silo} after {Waits} waits ({Waited}), past the busy-silo wait limit of {Limit}. A silo that does not answer for that long is not just catching up - look for a grain that never answers (deadlock, storage hang) - so this is a real failure")]
    internal static partial void StartupStepGaveUpWaitingForBusySilo(this ILogger<ChronicleServerStartupTask> logger, Exception exception, string step, string silo, int waits, TimeSpan waited, TimeSpan limit);

    [LoggerMessage(LogLevel.Critical, "Startup step '{Step}' still did not complete after {MaxRounds} rounds of {MaxAttempts} attempts. It is not waiting for a forming cluster or a busy silo any longer, so this is a real failure")]
    internal static partial void StartupStepExhaustedRetries(this ILogger<ChronicleServerStartupTask> logger, Exception exception, string step, int maxAttempts, int maxRounds);

    [LoggerMessage(LogLevel.Critical, "Startup step '{Step}' failed because a silo in this cluster most likely runs a Chronicle release this one cannot exchange grain calls with. Retrying cannot help while both releases share the cluster. Upgrade by stopping every silo and then starting this release, rather than replacing silos one at a time. See https://cratis.io/chronicle/hosting/rolling-deploy/ Local release: {LocalRelease}; cluster releases: {ClusterReleases}")]
    internal static partial void StartupStepReachedIncompatibleSilo(this ILogger<ChronicleServerStartupTask> logger, Exception exception, string step, string localRelease, string clusterReleases);

    [LoggerMessage(LogLevel.Critical, "This silo cannot join the cluster: it holds a Chronicle release from before the serializers were renamed to Cratis.Choreography (19.123.1), and releases on either side of that cannot exchange grain calls. Upgrade by stopping every silo and then starting this release, for example with the Recreate strategy in Kubernetes. See https://cratis.io/chronicle/hosting/rolling-deploy/ Local release: {LocalRelease}; cluster releases: {ClusterReleases}")]
    internal static partial void StartupRefusedBecauseOfIncompatibleRelease(this ILogger<ChronicleServerStartupTask> logger, string localRelease, string clusterReleases);

    [LoggerMessage(LogLevel.Critical, "Startup refused: {Description}")]
    internal static partial void StartupRefusedBecauseSystemDataIsMisplaced(this ILogger<ChronicleServerStartupTask> logger, string description);

    [LoggerMessage(LogLevel.Warning, "{Description}")]
    internal static partial void LegacySystemDataRetained(this ILogger<ChronicleServerStartupTask> logger, string description);

    [LoggerMessage(LogLevel.Critical, "Patch manager could not relocate to a kernel at least as new as the caller. Local release: {LocalRelease}; cluster releases: {ClusterReleases}")]
    internal static partial void PatchManagerCouldNotRelocate(this ILogger<ChronicleServerStartupTask> logger, string localRelease, string clusterReleases);

    [LoggerMessage(LogLevel.Error, "A patch could not complete, for example because a constraint index rebuild was not admitted or the event statistics recount could not be started, so it and every later patch remain pending and are retried on the next start; startup continues")]
    internal static partial void PatchingLeftPending(this ILogger<ChronicleServerStartupTask> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Skipping an event store registered without a name. Nothing can address it, so it is not started; remove the entry with an empty name from the cluster's event store registry")]
    internal static partial void SkippingEventStoreWithoutAName(this ILogger<ChronicleServerStartupTask> logger);

    [LoggerMessage(LogLevel.Information, "Startup phase '{Phase}' completed in {Duration}")]
    internal static partial void StartupPhaseCompleted(this ILogger<ChronicleServerStartupTask> logger, string phase, TimeSpan duration);

    [LoggerMessage(LogLevel.Information, "Startup completed in {Duration}; deferred work continues in the background")]
    internal static partial void StartupCompleted(this ILogger<ChronicleServerStartupTask> logger, TimeSpan duration);

    [LoggerMessage(LogLevel.Information, "Background startup work started for {EventStores} event store(s)")]
    internal static partial void DeferredStartupWorkStarted(this ILogger<ChronicleServerStartupTask> logger, int eventStores);

    [LoggerMessage(LogLevel.Information, "Background startup work for event store '{EventStore}' completed in {Duration} ({Namespaces} namespace(s), {Failed} failed, pass {Pass})")]
    internal static partial void DeferredStartupWorkEventStoreCompleted(this ILogger<ChronicleServerStartupTask> logger, EventStoreName eventStore, TimeSpan duration, int namespaces, int failed, int pass);

    [LoggerMessage(LogLevel.Warning, "Background startup work for event store '{EventStore}' namespace '{Namespace}' failed; it will be retried in {Delay}")]
    internal static partial void DeferredStartupWorkUnitFailed(this ILogger<ChronicleServerStartupTask> logger, Exception exception, EventStoreName eventStore, string @namespace, TimeSpan delay);

    [LoggerMessage(LogLevel.Information, "Background startup work finished in {Duration}: {Units} unit(s), {Failed} still failing after {Passes} pass(es)")]
    internal static partial void DeferredStartupWorkFinished(this ILogger<ChronicleServerStartupTask> logger, TimeSpan duration, int units, int failed, int passes);

    [LoggerMessage(LogLevel.Warning, "Background startup work gave up on {Failed} unit(s) after {Passes} pass(es). Grains still activate and repair themselves on first use; the next restart repeats this work")]
    internal static partial void DeferredStartupWorkGaveUp(this ILogger<ChronicleServerStartupTask> logger, int failed, int passes);

    [LoggerMessage(LogLevel.Information, "Background startup work stopped after {Duration} because the silo is shutting down")]
    internal static partial void DeferredStartupWorkStopped(this ILogger<ChronicleServerStartupTask> logger, TimeSpan duration);

    [LoggerMessage(LogLevel.Error, "Background startup work aborted unexpectedly. Grains still activate and repair themselves on first use; the next restart repeats this work")]
    internal static partial void DeferredStartupWorkAborted(this ILogger<ChronicleServerStartupTask> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Resuming persisted jobs did not finish within {Budget}; the remaining namespaces are resumed in the background")]
    internal static partial void JobRecoveryDeferred(this ILogger<ChronicleServerStartupTask> logger, Exception exception, TimeSpan budget);
}
