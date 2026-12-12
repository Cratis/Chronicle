// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// Defines the kinds of branches the catalog holds.
/// </summary>
public enum BranchKind
{
    /// <summary>
    /// A rehearsal: declared by the application, long-lived, seeing its origin live.
    /// </summary>
    Rehearsal = 0,

    /// <summary>
    /// A branch: started by application code at runtime with a lease, seeing its origin as it was at the fork point.
    /// </summary>
    Branch = 1
}
