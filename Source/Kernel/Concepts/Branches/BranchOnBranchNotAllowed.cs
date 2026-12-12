// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The exception that is thrown when a branch is started with another branch as its origin.
/// </summary>
/// <param name="origin">The origin that was asked for.</param>
public class BranchOnBranchNotAllowed(BranchOrigin origin) : Exception($"'{origin}' is a branch. A branch can only be started from main or a rehearsal, never from another branch.");
