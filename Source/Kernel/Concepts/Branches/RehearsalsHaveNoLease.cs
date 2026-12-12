// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The exception that is thrown when the lease of a rehearsal is renewed; rehearsals are exempt from leases.
/// </summary>
/// <param name="rehearsal">The name of the rehearsal.</param>
public class RehearsalsHaveNoLease(BranchName rehearsal) : Exception($"'{rehearsal}' is a rehearsal. Rehearsals are declared by the application and have no lease to renew.");
