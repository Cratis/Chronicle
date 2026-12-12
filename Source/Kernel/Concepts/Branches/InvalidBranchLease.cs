// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The exception that is thrown when a branch lease has a duration or a grace period that is not positive.
/// </summary>
/// <param name="reason">Why the lease was refused.</param>
public class InvalidBranchLease(string reason) : Exception($"The branch lease is not valid: {reason}.");
