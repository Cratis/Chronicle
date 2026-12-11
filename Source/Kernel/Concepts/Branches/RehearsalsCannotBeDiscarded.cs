// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The exception that is thrown when a rehearsal is discarded like a branch; rehearsals are declared by the application.
/// </summary>
/// <param name="rehearsal">The name of the rehearsal.</param>
public class RehearsalsCannotBeDiscarded(BranchName rehearsal) : Exception($"'{rehearsal}' is a rehearsal. Rehearsals are declared by the application and cannot be discarded like a branch.");
