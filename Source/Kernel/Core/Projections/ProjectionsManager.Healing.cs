// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Projections;

/// <content>
/// Notices projection observers that lost their subscription without the manager being told, and subscribes them again.
/// </content>
/// <remarks>
/// <para>
/// A projection is the kernel's own: no client holds its subscription, so a projection observer that is disconnected has no
/// reason to be, and nothing else would subscribe it. The manager knows which pairs it subscribed from an activation-local
/// cache, and only re-asks an observer when something happens in its namespace: a registration, a namespace being added, a
/// silo leaving, this grain activating. An observer that loses its subscription some other way - an activation collected
/// outside the dormant release, a queue that lost its entry - is not announced to the manager, so in a namespace where
/// nothing happens it stays disconnected, and every event of its types is read by nobody (#6789).
/// </para>
/// <para>
/// The cause found in production was the dormant release: an observer whose queue could not keep its entry persisted itself as
/// disconnected, which the observer no longer does. This look stays as a slow safety net for whatever else strands one, and it
/// is meant to find nothing: every heal is logged as a warning.
/// </para>
/// <para>
/// It asks storage which of the active projections are stored as disconnected, by identifier and without loading any state,
/// a few namespaces at a time, so a cluster with many namespaces costs few small reads every ten minutes.
/// </para>
/// </remarks>
public partial class ProjectionsManager
{
    /// <summary>
    /// How often the manager looks for projection observers that are disconnected, and how long after activation it first does.
    /// </summary>
    internal static readonly GrainTimerCreationOptions DisconnectedProjectionTimerOptions = new()
    {
        DueTime = TimeSpan.FromMinutes(2),
        Period = TimeSpan.FromMinutes(10),
        Interleave = true,
        KeepAlive = true
    };

    /// <summary>
    /// How many namespaces are looked at at the same time.
    /// </summary>
    internal const int MaxNamespacesLookedAtTogether = 4;

    IGrainTimer? _disconnectedProjectionTimer;
    bool _lookingForDisconnectedProjections;

    /// <summary>
    /// Subscribes again every projection observer that is stored as disconnected, in every namespace.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    internal async Task SubscribeDisconnectedProjections()
    {
        if (_lookingForDisconnectedProjections || _subscriptionCancellation.IsCancellationRequested)
        {
            return;
        }

        _lookingForDisconnectedProjections = true;
        try
        {
            var active = State.Projections.Where(definition => definition.IsActive).Select(definition => (ObserverId)definition.Identifier).ToHashSet();
            if (active.Count == 0)
            {
                return;
            }

            var namespaces = await GrainFactory.GetGrain<Namespaces.INamespaces>(_eventStoreName).GetAll();
            await Parallel.ForEachAsync(
                namespaces,
                new ParallelOptions { MaxDegreeOfParallelism = MaxNamespacesLookedAtTogether, CancellationToken = _subscriptionCancellation.Token },
                (@namespace, _) => new ValueTask(SubscribeDisconnectedProjectionsIn(@namespace, active)));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.FailedLookingForDisconnectedProjections(exception, _eventStoreName);
        }
        finally
        {
            _lookingForDisconnectedProjections = false;
        }
    }

    void WatchForDisconnectedProjections()
    {
        _disconnectedProjectionTimer?.Dispose();
        _disconnectedProjectionTimer = this.RegisterGrainTimer(
            _ => SubscribeDisconnectedProjections(),
            DisconnectedProjectionTimerOptions);
    }

    async Task SubscribeDisconnectedProjectionsIn(EventStoreNamespaceName @namespace, HashSet<ObserverId> active)
    {
        try
        {
            var disconnected = (await storage.GetEventStore(_eventStoreName).GetNamespace(@namespace).Observers.GetDisconnected(active)).ToArray();
            if (disconnected.Length == 0)
            {
                return;
            }

            logger.SubscribingDisconnectedProjections(disconnected.Length, _eventStoreName, @namespace);
            foreach (var definition in State.Projections.Where(definition => disconnected.Contains(definition.Identifier)))
            {
                // Owed, so the observer is asked to subscribe afresh instead of being believed when it says it is established.
                _subscribed.TryRemove((definition.Identifier, @namespace), out _);
                _owedResubscribe.TryAdd((definition.Identifier, @namespace), default);
            }

            await EnsureSubscribedIn(@namespace);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.FailedLookingForDisconnectedProjections(exception, _eventStoreName);
        }
    }
}
