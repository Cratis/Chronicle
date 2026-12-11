// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <summary>
    /// Position a new observer of the event log of a branch right after the fork point.
    /// </summary>
    /// <param name="storageWasReset">Whether the observer has never been persisted.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// A branch reads its event log as one sequence, the origin up to the fork point and then its own events, and its
    /// read models start from the origin's as they were at the fork point. An observer that started from the first event
    /// would apply the origin's events a second time, so a new one starts with the branch's own events. A replay still
    /// starts from the first event, and reads the origin up to the fork point before the branch.
    /// </remarks>
    async Task PositionAtForkPointWhenNew(bool storageWasReset)
    {
        if (!storageWasReset ||
            !_observerKey.EventSequenceId.IsEventLog ||
            !BranchScope.TryParse(_observerKey.Namespace, out var scope) ||
            !scope.IsBranch)
        {
            return;
        }

        var branch = await GrainFactory.GetGrain<IBranchCatalog>(new BranchCatalogKey(_observerKey.EventStore, scope.Namespace)).Find(scope);
        if (branch?.ForkPoint.IsActualValue != true)
        {
            return;
        }

        var first = branch.ForkPoint.Next();
        if (!State.NextEventSequenceNumber.IsActualValue || State.NextEventSequenceNumber.Value < first.Value)
        {
            State = State with { NextEventSequenceNumber = first };
        }
    }
}
