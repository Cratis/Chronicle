// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Observation;
using Microsoft.Extensions.Logging;
using ObserverInformation = Cratis.Chronicle.Contracts.Observation.ObserverInformation;
using ObserverRunningState = Cratis.Chronicle.Contracts.Observation.ObserverRunningState;

namespace Cratis.Chronicle.Discovery;

/// <summary>
/// Compares discovered artifacts with stored identities before registration.
/// </summary>
/// <param name="servicesAccessor">The kernel services accessor.</param>
/// <param name="eventStore">The event store to inspect.</param>
/// <param name="namespace">The namespace to inspect.</param>
/// <param name="eventTypes">The discovered event types.</param>
/// <param name="logger">The diagnostic logger.</param>
/// <param name="timeProvider">The clock for the diagnostic deadline. Defaults to the system clock.</param>
internal class ArtifactIdentityDriftDetector(
    IChronicleServicesAccessor servicesAccessor,
    EventStoreName eventStore,
    EventStoreNamespaceName @namespace,
    Events.IEventTypes eventTypes,
    ILogger logger,
    TimeProvider? timeProvider = null)
{
    /// <summary>
    /// Detects likely identity changes without failing on unavailable diagnostics.
    /// </summary>
    /// <param name="current">The current artifacts.</param>
    /// <returns>The findings, including declared renames regardless of subscription status.</returns>
    internal async Task<IImmutableList<ArtifactIdentityDrift>> Detect(DiscoveryReport current)
    {
        try
        {
            // This diagnostic must not hold startup indefinitely when the kernel is slow.
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5), timeProvider ?? TimeProvider.System);
            var observers = (await (await servicesAccessor.GetServices(deadline.Token)).Observers.GetObservers(
                new AllObserversRequest { EventStore = eventStore, Namespace = @namespace }, deadline.Token)).ToArray();
            var drift = ImmutableList.CreateBuilder<ArtifactIdentityDrift>();

            // Both checks share the deadline, so they run side by side: neither may use up the time the other needs.
            var eventTypeDrift = DetectEventTypeDrift(current, deadline.Token);

            var declaredConfirmationTimedOut = false;
            foreach (var (candidate, former, startPolicy) in ObserverIdentityDrift.FindCandidates(observers, current))
            {
                // Kernel-owned projections remain subscribed until registration retires their old identities, so they need no confirmation.
                if (startPolicy is { } policy)
                {
                    var subscription = await ConfirmSubscription(former, declared: true, deadline.Token);
                    declaredConfirmationTimedOut |= subscription == FormerObserverSubscription.Unknown && deadline.IsCancellationRequested;
                    drift.Add(candidate with { DeclaredRename = new(former.EventSequenceId, RecordedProgress(former), subscription, policy) });
                }
                else if (candidate.Kind == ArtifactKind.Projection || await ConfirmSubscription(former, declared: false, deadline.Token) == FormerObserverSubscription.NotSubscribed)
                {
                    drift.Add(candidate);
                }
            }

            if (declaredConfirmationTimedOut) logger.DeclaredRenameConfirmationTimedOut(eventStore, @namespace);

            // Event types come first in the result.
            drift.InsertRange(0, await eventTypeDrift);

            foreach (var finding in drift)
            {
                Log(finding);
            }

            return drift.ToImmutable();
        }
        catch (Exception exception)
        {
            logger.IdentityDriftCheckSkipped(exception, eventStore, @namespace);
            return ImmutableList<ArtifactIdentityDrift>.Empty;
        }
    }

    static FormerObserverProgress? RecordedProgress(ObserverInformation former) =>
        former is { RunningState: ObserverRunningState.Unknown, NextEventSequenceNumber: 0, LastHandledEventSequenceNumber: ulong.MaxValue, HandledEventCount: 0 }
            ? null
            : new(former.NextEventSequenceNumber, former.TailEventSequenceNumber, former.HandledEventCount, former.RunningState.ToClient());

    async Task<IReadOnlyList<ArtifactIdentityDrift>> DetectEventTypeDrift(DiscoveryReport current, CancellationToken cancellationToken)
    {
        try
        {
            var stored = await (await servicesAccessor.GetServices(cancellationToken)).EventTypes.AllEventTypes(
                new AllEventTypesRequest { EventStore = eventStore }, cancellationToken).EnsureSuccess();
            return EventTypeIdentityDrift.Find(stored, current, id => eventTypes.GetSchemaFor(id).ToJson()).ToArray();
        }
        catch (Exception exception)
        {
            logger.EventTypeIdentityDriftCheckSkipped(exception, eventStore);
            return [];
        }
    }

    async Task<FormerObserverSubscription> ConfirmSubscription(ObserverInformation observer, bool declared, CancellationToken cancellationToken)
    {
        try
        {
            // A consumed deadline should not make another declared pair wait on the connection or the kernel.
            if (declared) cancellationToken.ThrowIfCancellationRequested();
            var information = await (await servicesAccessor.GetServices(cancellationToken)).Observers.GetObserverInformation(
                new GetObserverInformationRequest
                {
                    EventStore = eventStore,
                    Namespace = @namespace,
                    ObserverId = observer.Id,
                    EventSequenceId = observer.EventSequenceId
                },
                cancellationToken);

            return information.IsSubscribed ? FormerObserverSubscription.Subscribed : FormerObserverSubscription.NotSubscribed;
        }
        catch (Exception exception)
        {
            if (declared) logger.DeclaredRenameConfirmationFailed(exception, observer.Id);
            else logger.IdentityDriftConfirmationFailed(exception, observer.Id);
            return FormerObserverSubscription.Unknown;
        }
    }

    void Log(ArtifactIdentityDrift drift)
    {
        if (drift.DeclaredRename is { } rename)
        {
            var details = DeclaredRenameDescription.Format(rename);
            if (drift.Kind == ArtifactKind.Reactor)
            {
                logger.ReactorDeclaredRenamed(drift.PreviousId, drift.CurrentId, eventStore, @namespace, details);
            }
            else
            {
                logger.ReducerDeclaredRenamed(drift.PreviousId, drift.CurrentId, eventStore, @namespace, details);
            }
            return;
        }

        switch (drift.Kind)
        {
            case ArtifactKind.Reactor:
                logger.ReactorLikelyRenamed(drift.PreviousId, drift.CurrentId, eventStore, @namespace);
                break;
            case ArtifactKind.EventType:
                logger.EventTypeLikelyRenamed(drift.PreviousId, drift.CurrentId, eventStore);
                break;
            default:
                logger.ObserverLikelyRenamed(drift.Kind, drift.PreviousId, drift.CurrentId, eventStore, @namespace);
                break;
        }
    }
}
