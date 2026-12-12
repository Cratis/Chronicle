// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.Sinks.Overlays;

/// <summary>
/// Defines a system that knows which open branches forked from an origin before an event of the origin.
/// </summary>
/// <remarks>
/// The answer must include every branch started before the event was appended, so no change the event makes can reach a
/// branch that should not see it.
/// </remarks>
public interface ISnapshotBranches
{
    /// <summary>
    /// Get the branches that forked from an origin before an event of the origin.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/>.</param>
    /// <param name="origin">The <see cref="EventStoreNamespaceName"/> of the origin: a namespace, or the scoped namespace of a rehearsal.</param>
    /// <param name="eventSequenceNumber">The <see cref="EventSequenceNumber"/> of the event in the origin.</param>
    /// <returns>The <see cref="BranchForkPoint">fork points</see> of the branches that must not see the event's changes.</returns>
    Task<IReadOnlyList<BranchForkPoint>> ForkedBefore(EventStoreName eventStore, EventStoreNamespaceName origin, EventSequenceNumber eventSequenceNumber);
}
