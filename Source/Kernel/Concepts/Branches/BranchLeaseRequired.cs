// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The exception that is thrown when a branch is started without a lease.
/// </summary>
public class BranchLeaseRequired() : Exception("A branch requires a lease with a duration and a grace period. There is no default, so an abandoned branch can never live forever by accident.");
