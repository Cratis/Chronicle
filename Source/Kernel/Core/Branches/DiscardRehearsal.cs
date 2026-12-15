// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Discards a rehearsal or previews the storage that would be removed.
/// </summary>
/// <param name="EventStore">The <see cref="EventStoreName"/>.</param>
/// <param name="Namespace">The production <see cref="EventStoreNamespaceName"/>.</param>
/// <param name="Rehearsal">The <see cref="RehearsalName"/>.</param>
/// <param name="DryRun">Whether to return the targets without deleting them.</param>
[StoreAccess(StoreAccess.Manage)]
[Command]
[BelongsTo(WellKnownServices.Branches)]
public record DiscardRehearsal(EventStoreName EventStore, EventStoreNamespaceName Namespace, RehearsalName Rehearsal, bool DryRun = false)
{
    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/> for accessing rehearsal storage cleanup.</param>
    /// <returns>The storage targets.</returns>
    public Task<RehearsalDiscardTargets> Handle(IGrainFactory grainFactory)
    {
        RehearsalDiscardScope.RequireDryRun(DryRun);
        return grainFactory.GetGrain<IBranchStorageCleanup>(new BranchCatalogKey(EventStore, Namespace)).DiscardRehearsal(Rehearsal, DryRun);
    }
}
