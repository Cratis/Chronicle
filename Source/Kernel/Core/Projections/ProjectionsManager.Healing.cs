// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections;

/// <content>
/// Notices projection observers that lost their subscription without the manager being told, so the repair pass subscribes them again.
/// </content>
/// <remarks>
/// <para>
/// A projection is the kernel's own: no client holds its subscription, so a projection observer that is disconnected has no
/// reason to be, and nothing else would subscribe it. The manager knows which pairs it subscribed from an activation-local
/// cache, and only re-asks an observer when something happens in its namespace: a registration, a namespace being added, a
/// silo leaving, this grain activating. An observer that loses its subscription some other way is not announced to the
/// manager, so in a namespace where nothing happens it stays disconnected, and every event of its types is read by nobody
/// (#6789).
/// </para>
/// <para>
/// The cause found in production was the dormant release: an observer whose queue could not keep its entry persisted itself as
/// disconnected, which the observer no longer does. This look stays as a slow safety net for whatever else strands one, and it
/// is meant to find nothing: every projection it finds is logged as a warning.
/// </para>
/// <para>
/// It is a step of the repair pass (<see cref="ResubscribeMissingProjections"/>), not a second pass: it only marks what storage
/// says is disconnected as owed, and the pass subscribes the owed pairs the way it does for a registration. It runs on the
/// timer that already watches for departed silos, every <see cref="StoredStateCheckInterval"/>, and asks storage which of the
/// active projections are stored as disconnected, by identifier and without loading any state, a few namespaces at a time.
/// </para>
/// </remarks>
public partial class ProjectionsManager
{
    /// <summary>
    /// How many namespaces are examined concurrently.
    /// </summary>
    internal const int MaxNamespacesLookedAtTogether = 4;

    /// <summary>
    /// How often the repair pass also looks at what is stored.
    /// </summary>
    internal static readonly TimeSpan StoredStateCheckInterval = TimeSpan.FromMinutes(10);

    bool _checkStoredObserverStates;

    /// <summary>
    /// Looks at what is stored and subscribes every projection observer that is stored as disconnected, in every namespace.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    internal Task SubscribeDisconnectedProjections()
    {
        _checkStoredObserverStates = true;
        return ResubscribeProjectionsThatAreNotSubscribed();
    }

    /// <summary>
    /// Marks the projection observers that are stored as disconnected as owed a subscription, when a check of the stored states is due.
    /// </summary>
    /// <param name="namespaces">The namespaces of the event store.</param>
    /// <param name="activeDefinitions">The active projection definitions.</param>
    /// <returns>Awaitable task.</returns>
    async Task MarkDisconnectedProjectionsOwed(IEnumerable<EventStoreNamespaceName> namespaces, IReadOnlyCollection<ProjectionDefinition> activeDefinitions)
    {
        if (!_checkStoredObserverStates)
        {
            return;
        }

        _checkStoredObserverStates = false;
        var active = activeDefinitions.Select(definition => (ObserverId)definition.Identifier).ToHashSet();
        if (active.Count == 0)
        {
            return;
        }

        try
        {
            await Parallel.ForEachAsync(
                namespaces,
                new ParallelOptions { MaxDegreeOfParallelism = MaxNamespacesLookedAtTogether, CancellationToken = _subscriptionCancellation.Token },
                async (@namespace, cancellationToken) =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var disconnected = (await storage.GetEventStore(_eventStoreName).GetNamespace(@namespace).Observers.GetDisconnected(active)).ToHashSet();

                    // Only a pair the manager believes it subscribed is unexplained. One it has not subscribed yet - every projection
                    // is stored as disconnected after a restart - is the repair pass's own work, and forcing it again would only
                    // double that work on a kernel that is already busy with it.
                    var believedSubscribed = activeDefinitions
                        .Where(definition => disconnected.Contains(definition.Identifier) && _subscribed.ContainsKey((definition.Identifier, @namespace)))
                        .ToArray();
                    if (believedSubscribed.Length == 0)
                    {
                        return;
                    }

                    logger.SubscribingDisconnectedProjections(believedSubscribed.Length, _eventStoreName, @namespace);
                    foreach (var definition in believedSubscribed)
                    {
                        // Owed, so the observer is asked to subscribe afresh instead of being believed when it says it is established.
                        _subscribed.TryRemove((definition.Identifier, @namespace), out _);
                        _owedResubscribe.TryAdd((definition.Identifier, @namespace), default);
                    }
                });
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.FailedLookingForDisconnectedProjections(exception, _eventStoreName);
        }
    }
}
