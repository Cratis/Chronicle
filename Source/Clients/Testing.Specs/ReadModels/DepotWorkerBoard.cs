// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Testing.ReadModels;

/// <summary>
/// Read model where <see cref="ShiftLogged"/> adds a plain value to one collection and a keyed child to another.
/// </summary>
/// <param name="Id">Depot identifier.</param>
/// <param name="Workers">The workers, added as plain values.</param>
/// <param name="Shifts">The shifts, keyed by <see cref="ShiftLogged.Worker"/>.</param>
public record DepotWorkerBoard(
    Guid Id,
    IEnumerable<string> Workers,
    IEnumerable<ShiftEntry> Shifts);
