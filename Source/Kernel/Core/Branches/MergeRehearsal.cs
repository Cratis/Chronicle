// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents the command for merging a rehearsal into main, which deletes the rehearsal. Only a rehearsal registered to
/// allow merging can be merged; its next use starts it again, fresh and empty.
/// </summary>
/// <param name="EventStore">The <see cref="EventStoreName"/>.</param>
/// <param name="Namespace">The <see cref="EventStoreNamespaceName"/> the rehearsal belongs to.</param>
/// <param name="Rehearsal">The <see cref="RehearsalName"/>.</param>
/// <param name="SequenceNumbers">The sequence numbers of the events in the rehearsal's event log to merge; empty merges every event.</param>
[StoreAccess(StoreAccess.Append)]
[Command]
[BelongsTo(WellKnownServices.Branches)]
public record MergeRehearsal(EventStoreName EventStore, EventStoreNamespaceName Namespace, RehearsalName Rehearsal, IEnumerable<ulong> SequenceNumbers)
{
    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <param name="merger">The <see cref="IBranchMerger"/>.</param>
    /// <returns>Awaitable task.</returns>
    public Task Handle(IBranchMerger merger) =>
        merger.Merge(EventStore, BranchScope.ForRehearsal(Namespace, Rehearsal), (SequenceNumbers ?? []).Select(_ => new Concepts.Events.EventSequenceNumber(_)));
}
