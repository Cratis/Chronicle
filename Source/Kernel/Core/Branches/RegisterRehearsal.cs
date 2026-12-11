// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents the command for registering a rehearsal the application declared, with its merge setting.
/// </summary>
/// <param name="EventStore">The <see cref="EventStoreName"/>.</param>
/// <param name="Namespace">The <see cref="EventStoreNamespaceName"/>.</param>
/// <param name="Rehearsal">The <see cref="RehearsalName"/>.</param>
/// <param name="AllowMerge">Whether the rehearsal may be merged into main; off unless the application opts in.</param>
[StoreAccess(StoreAccess.Append)]
[Command]
[BelongsTo(WellKnownServices.Branches)]
public record RegisterRehearsal(EventStoreName EventStore, EventStoreNamespaceName Namespace, RehearsalName Rehearsal, bool AllowMerge = false)
{
    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/> to get the branch catalog with.</param>
    /// <returns>Awaitable task.</returns>
    public Task Handle(IGrainFactory grainFactory) =>
        grainFactory.GetGrain<IBranchCatalog>(new BranchCatalogKey(EventStore, Namespace)).RegisterRehearsal(Rehearsal, AllowMerge);
}
