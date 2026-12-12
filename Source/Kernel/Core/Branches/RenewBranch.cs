// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents the command for renewing the lease of a branch, which also makes an expired branch writable again.
/// </summary>
/// <param name="EventStore">The <see cref="EventStoreName"/>.</param>
/// <param name="Namespace">The <see cref="EventStoreNamespaceName"/>.</param>
/// <param name="Name">The <see cref="BranchName"/>.</param>
/// <param name="Id">The <see cref="BranchId"/>.</param>
[StoreAccess(StoreAccess.Append)]
[Command]
[BelongsTo(WellKnownServices.Branches)]
public record RenewBranch(EventStoreName EventStore, EventStoreNamespaceName Namespace, BranchName Name, BranchId Id)
{
    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/> to get the branch catalog with.</param>
    /// <returns>Awaitable task.</returns>
    public Task Handle(IGrainFactory grainFactory) =>
        grainFactory.GetGrain<IBranchCatalog>(new BranchCatalogKey(EventStore, Namespace)).Renew(Name, Id);
}
