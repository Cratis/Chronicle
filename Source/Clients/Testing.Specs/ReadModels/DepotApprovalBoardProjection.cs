// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Testing.ReadModels;

/// <summary>
/// Fluent projection for <see cref="DepotApprovalBoard"/> where one event adds a child with the same key to two collections.
/// </summary>
public class DepotApprovalBoardProjection : IProjectionFor<DepotApprovalBoard>
{
    /// <inheritdoc/>
    public void Define(IProjectionBuilderFor<DepotApprovalBoard> builder) => builder
        .Children(_ => _.Shifts, shifts => shifts
            .IdentifiedBy(_ => _.Worker)
            .From<ShiftLogged>(from => from.UsingKey(e => e.Worker)))
        .Children(_ => _.ToApprove, shifts => shifts
            .IdentifiedBy(_ => _.Worker)
            .From<ShiftLogged>(from => from.UsingKey(e => e.Worker)));
}
