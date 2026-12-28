// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Testing.ReadModels;

/// <summary>
/// Read model with two child collections that <see cref="ShiftLogged"/> feeds with the same key.
/// </summary>
/// <param name="Id">Depot identifier.</param>
/// <param name="Shifts">Every shift, keyed by <see cref="ShiftLogged.Worker"/>.</param>
/// <param name="ToApprove">The shifts to approve, keyed by <see cref="ShiftLogged.Worker"/>.</param>
public record DepotApprovalBoard(
    Guid Id,
    IEnumerable<ShiftEntry> Shifts,
    IEnumerable<ShiftEntry> ToApprove);
