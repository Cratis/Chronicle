// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents the command for starting a branch.
/// </summary>
/// <param name="EventStore">The <see cref="EventStoreName"/>.</param>
/// <param name="Namespace">The <see cref="EventStoreNamespaceName"/>.</param>
/// <param name="Name">The <see cref="BranchName"/>: what kind of work the branch holds.</param>
/// <param name="Id">The <see cref="BranchId"/> supplied by the application, to get the same branch back later.</param>
/// <param name="Origin">The <see cref="BranchOrigin"/>: <c language="text">Main</c> or the name of a registered rehearsal.</param>
/// <param name="Tags">The tags to give the branch.</param>
/// <param name="LeaseDuration">How long the branch lives without being renewed. Required; there is no default.</param>
/// <param name="GracePeriod">How long the branch stays, read-only, after its lease ran out. Required; there is no default.</param>
[StoreAccess(StoreAccess.Append)]
[Command]
[BelongsTo(WellKnownServices.Branches)]
public record StartBranch(
    EventStoreName EventStore,
    EventStoreNamespaceName Namespace,
    BranchName Name,
    BranchId Id,
    BranchOrigin Origin,
    IEnumerable<string> Tags,
    TimeSpan LeaseDuration,
    TimeSpan GracePeriod)
{
    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/> to get the branch catalog with.</param>
    /// <returns>Awaitable task.</returns>
    public Task Handle(IGrainFactory grainFactory) =>
        grainFactory.GetGrain<IBranchCatalog>(new BranchCatalogKey(EventStore, Namespace))
            .Start(Name, Id, Origin, Tags ?? [], BranchLease.EnsureValid(new(LeaseDuration, GracePeriod)));
}
