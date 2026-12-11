// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The exception that is thrown when merging a rehearsal that was not registered to allow merging.
/// </summary>
/// <param name="name">The <see cref="BranchName"/> of the rehearsal.</param>
public class RehearsalMergeNotAllowed(BranchName name)
    : Exception($"Rehearsal '{name}' does not allow merging. Register it with merging allowed to merge it into main.");
