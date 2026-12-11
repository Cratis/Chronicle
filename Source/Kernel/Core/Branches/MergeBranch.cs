// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents the command for merging a branch into its origin, which ends it.
/// </summary>
/// <param name="EventStore">The <see cref="EventStoreName"/>.</param>
/// <param name="Namespace">The <see cref="EventStoreNamespaceName"/> the branch belongs to.</param>
/// <param name="Name">The <see cref="BranchName"/>.</param>
/// <param name="Id">The <see cref="BranchId"/>.</param>
/// <param name="SequenceNumbers">The sequence numbers of the events in the branch's event log to merge; empty merges every event.</param>
[StoreAccess(StoreAccess.Append)]
[Command]
[BelongsTo(WellKnownServices.Branches)]
public record MergeBranch(EventStoreName EventStore, EventStoreNamespaceName Namespace, BranchName Name, BranchId Id, IEnumerable<ulong> SequenceNumbers)
{
    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/> to get the branch catalog with.</param>
    /// <param name="merger">The <see cref="IBranchMerger"/>.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="BranchNotFound">There is no branch with the name and identifier.</exception>
    public async Task Handle(IGrainFactory grainFactory, IBranchMerger merger)
    {
        var branch = await grainFactory.GetGrain<IBranchCatalog>(new BranchCatalogKey(EventStore, Namespace)).Get(Name, Id);
        if (branch?.IsRehearsal != false)
        {
            throw new BranchNotFound(Name, Id);
        }

        await merger.Merge(EventStore, BranchScope.For(Namespace, branch), (SequenceNumbers ?? []).Select(_ => new Concepts.Events.EventSequenceNumber(_)));
    }
}
