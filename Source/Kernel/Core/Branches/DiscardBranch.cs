// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents the command for discarding a branch on purpose.
/// </summary>
/// <param name="EventStore">The <see cref="EventStoreName"/>.</param>
/// <param name="Namespace">The <see cref="EventStoreNamespaceName"/>.</param>
/// <param name="Name">The <see cref="BranchName"/>.</param>
/// <param name="Id">The <see cref="BranchId"/>.</param>
[StoreAccess(StoreAccess.Append)]
[Command]
[BelongsTo(WellKnownServices.Branches)]
public record DiscardBranch(EventStoreName EventStore, EventStoreNamespaceName Namespace, BranchName Name, BranchId Id)
{
    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/> to get the branch catalog with.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="BranchStorageRemovalFailed">The branch was discarded but its storage could not be removed.</exception>
    /// <remarks>
    /// The catalog records the discard and starts deleting what the branch stored; the command returns once that is deleted.
    /// If removal fails, the branch stays discarded and the catalog will retry the deletion.
    /// </remarks>
    public async Task Handle(IGrainFactory grainFactory)
    {
        var key = new BranchCatalogKey(EventStore, Namespace);
        var discarded = await grainFactory.GetGrain<IBranchCatalog>(key).Discard(Name, Id);
        await grainFactory.GetGrain<IBranchStorageCleanup>(key).Remove(BranchScope.For(Namespace, discarded));
    }
}
