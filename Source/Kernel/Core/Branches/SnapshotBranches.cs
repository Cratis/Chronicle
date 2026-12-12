// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Sinks.Overlays;
using Cratis.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents an implementation of <see cref="ISnapshotBranches"/> that keeps the fork points of each origin in memory and
/// asks the branch catalog only for events it has not been asked about.
/// </summary>
/// <param name="services">The <see cref="IServiceProvider"/> the <see cref="IGrainFactory"/> for reaching the branch catalog is resolved from when first needed, since storage depends on this and the grain factory on storage.</param>
/// <param name="clock">Optional <see cref="TimeProvider"/>; defaults to <see cref="TimeProvider.System"/>.</param>
/// <remarks>
/// <para>
/// The branch catalog answers with every branch started before it answered, and a branch started later takes the tail of
/// its origin as its fork point. So once it has answered for an event, no branch it did not mention can have forked
/// before that event or any earlier one: the fork points held here are complete for every event up to the highest one
/// asked about. Only a later event needs to ask again, which in practice is the first change each new event makes.
/// </para>
/// <para>
/// Branches that ended are dropped at the next answer; fork points older than <see cref="MaximumAge"/> are asked for
/// again, so a version is not kept for a branch long after it ended.
/// </para>
/// </remarks>
[Singleton]
public class SnapshotBranches(IServiceProvider services, TimeProvider? clock = null) : ISnapshotBranches
{
    /// <summary>
    /// How long fork points are used before the branch catalog is asked again, even for events it already answered for.
    /// </summary>
    public static readonly TimeSpan MaximumAge = TimeSpan.FromSeconds(10);

    readonly TimeProvider _clock = clock ?? TimeProvider.System;
    readonly ConcurrentDictionary<(EventStoreName EventStore, EventStoreNamespaceName Origin), Known> _known = new();

    /// <summary>
    /// Forget every fork point held in memory, so the branch catalog is asked again for the next event.
    /// </summary>
    /// <remarks>
    /// The fork points held here are complete only while an origin's sequence numbers keep growing. When storage is wiped
    /// in development and testing, numbering starts over, and fork points answered for the old numbers would hide
    /// branches started since.
    /// </remarks>
    public void Forget() => _known.Clear();

    /// <inheritdoc/>
    public async Task<IReadOnlyList<BranchForkPoint>> ForkedBefore(EventStoreName eventStore, EventStoreNamespaceName origin, EventSequenceNumber eventSequenceNumber)
    {
        if (!eventSequenceNumber.IsActualValue || !TryGetCatalog(eventStore, origin, out var catalogKey, out var branchOrigin))
        {
            return [];
        }

        var known = _known.GetOrAdd((eventStore, origin), _ => new Known());
        var now = _clock.GetUtcNow();
        var current = known.Current;
        if (current?.Covers(eventSequenceNumber, now) == true)
        {
            return current.ForkPoints.ForkedBefore(eventSequenceNumber);
        }

        await known.Lock.WaitAsync();
        try
        {
            current = known.Current;
            if (current?.Covers(eventSequenceNumber, now) != true)
            {
                var catalog = services.GetRequiredService<IGrainFactory>().GetGrain<IBranchCatalog>(catalogKey);
                var forkPoints = new BranchForkPoints(await catalog.GetForkPoints(branchOrigin));
                var coveredUpTo = current?.CoveredUpTo.Value > eventSequenceNumber.Value ? current.CoveredUpTo : eventSequenceNumber;
                current = new Answer(forkPoints, coveredUpTo, now);
                known.Current = current;
            }

            return current.ForkPoints.ForkedBefore(eventSequenceNumber);
        }
        finally
        {
            known.Lock.Release();
        }
    }

    static bool TryGetCatalog(EventStoreName eventStore, EventStoreNamespaceName origin, out BranchCatalogKey catalogKey, out BranchOrigin branchOrigin)
    {
        if (!BranchScope.IsScoped(origin))
        {
            catalogKey = new(eventStore, origin);
            branchOrigin = BranchOrigin.Main;
            return true;
        }

        // Only a rehearsal can be an origin; a branch has no branches of its own.
        if (BranchScope.TryParse(origin, out var scope) && scope.IsRehearsal)
        {
            catalogKey = new(eventStore, scope.Namespace);
            branchOrigin = BranchOrigin.From(scope.Rehearsal);
            return true;
        }

        catalogKey = default!;
        branchOrigin = default!;
        return false;
    }

    sealed record Answer(BranchForkPoints ForkPoints, EventSequenceNumber CoveredUpTo, DateTimeOffset Asked)
    {
        public bool Covers(EventSequenceNumber eventSequenceNumber, DateTimeOffset now) =>
            eventSequenceNumber.Value <= CoveredUpTo.Value && now - Asked < MaximumAge;
    }

    sealed class Known
    {
        public SemaphoreSlim Lock { get; } = new(1, 1);

        public Answer? Current { get; set; }
    }
}
