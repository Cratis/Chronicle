// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The exception that is thrown when a branch lease has a duration or a grace period that is not positive.
/// </summary>
/// <param name="lease">The <see cref="BranchLease"/> that was refused.</param>
public class InvalidBranchLease(BranchLease lease)
    : Exception($"A branch lease needs a positive duration and grace period; got {lease.Duration} and {lease.GracePeriod}.");
